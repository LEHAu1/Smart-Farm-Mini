[CmdletBinding()]
param(
    # Without this explicit switch, the script runs read-only preflight only.
    # Pass it only after the operator has approved starting the Fresh E2E API.
    [switch]$OperatorApproved
)
Add-Type -AssemblyName System.Net.Http -ErrorAction Stop
$ErrorActionPreference = 'Stop'

# This launcher is intentionally pinned to one disposable database and one
# telemetry identity. It never reads or falls back to a Development DB value.
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'backend\SmartFarm.WebAPI\SmartFarm.WebAPI.csproj'
$databaseName = 'SmartFarmMini_E2E_Fresh_20261126'
$deviceCode = 'FARM-ESP32-001'
$brokerHost = 'w9d01192.ala.asia-southeast1.emqxsl.com'
$brokerPort = 8883
$telemetryTopic = "smartfarm/device/$deviceCode/telemetry"
$baseUrl = 'http://127.0.0.1:5206'
$buildRoot = Join-Path $PSScriptRoot 'test-results\fresh-e2e-backend-build'
$apiDll = $null

function Invoke-FreshDatabasePreflight {
    $sql = @"
SET NOCOUNT ON;
IF DB_NAME() <> N'$databaseName'
    THROW 50001, 'Fresh E2E database identity mismatch.', 1;
SELECT CONCAT('DB|', DB_NAME());
SELECT CONCAT('DEVICE|', COUNT(*), '|', COALESCE(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0))
FROM dbo.Devices
WHERE DeviceCode = N'$deviceCode';
"@

    $sqlOutput = & sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d $databaseName -b -h -1 -W -Q $sql 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw 'Read-only Fresh E2E SQL preflight failed; Backend was not started.'
    }

    $rows = @($sqlOutput | ForEach-Object { "$($_)".Trim() } | Where-Object { $_ })
    if ($rows -notcontains "DB|$databaseName") {
        throw 'SQL preflight did not confirm the exact Fresh E2E database; Backend was not started.'
    }
    if ($rows -notcontains 'DEVICE|1|1') {
        throw 'SQL preflight did not find exactly one active FARM-ESP32-001; Backend was not started.'
    }
}

function Get-ApprovedSecrets {
    # Capture command output in memory. Never write or emit the returned values.
    $lines = & dotnet user-secrets list --project $project 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw 'Unable to read the approved Web API User Secrets store; Backend was not started.'
    }

    $values = @{}
    foreach ($line in $lines) {
        if ("$line" -match '^\s*([^=]+?)\s*=\s*(.*)$') {
            $values[$Matches[1].Trim()] = $Matches[2].Trim()
        }
    }

    $result = @{
        MqttPassword = $values['Mqtt:BackendE2E:Password']
        JwtSecret = $values['JwtSettings:SecretKey']
    }
    $values.Clear()
    $lines = $null

    if ([string]::IsNullOrWhiteSpace($result.MqttPassword)) {
        throw 'Required User Secret Mqtt:BackendE2E:Password is missing; Backend was not started.'
    }
    if ([string]::IsNullOrWhiteSpace($result.JwtSecret)) {
        throw 'Required JWT signing User Secret is missing; Backend was not started.'
    }

    return $result
}

function Get-HealthSnapshot([System.Net.Http.HttpClient]$client) {
    try {
        $response = $client.GetAsync("$baseUrl/health/ready").GetAwaiter().GetResult()
        $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        return ($body | ConvertFrom-Json)
    }
    catch {
        return $null
    }
}

function Start-ApiProcess([bool]$mqttEnabled, [string]$clientId) {
    $connectionString = "Server=(localdb)\MSSQLLocalDB;Database=$databaseName;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
    $settings = @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        ASPNETCORE_URLS = $baseUrl
        'ConnectionStrings__DefaultConnection' = $connectionString
        JwtSettings__SecretKey = $script:jwtSecret
        Mqtt__Enabled = ([string]$mqttEnabled).ToLowerInvariant()
        Mqtt__Host = $brokerHost
        Mqtt__Port = [string]$brokerPort
        Mqtt__UseTls = 'true'
        Mqtt__Username = 'smartfarm_backend'
        Mqtt__Password = $script:mqttPassword
        CommandQueue__CommandCreationEnabled = 'false'
        Mqtt__CommandDispatchEnabled = 'false'
        Mqtt__TelemetryTopicFilter = $telemetryTopic
        Mqtt__TelemetryDeviceCode = $deviceCode
        Mqtt__AcknowledgementTopicFilter = ''
        Mqtt__ClientId = $clientId
    }

    $saved = @{}
    try {
        foreach ($name in $settings.Keys) {
            $saved[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
            [Environment]::SetEnvironmentVariable($name, [string]$settings[$name], 'Process')
        }

        # Invoke the built DLL directly so this PID is the API host PID. This
        # lets cleanup stop only the process created by this launcher.
        $arguments = "`"$apiDll`" --urls $baseUrl"
        return Start-Process -FilePath 'dotnet' -ArgumentList $arguments -WorkingDirectory $repoRoot -WindowStyle Hidden -PassThru
    }
    finally {
        foreach ($name in $settings.Keys) {
            [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process')
        }
        $connectionString = $null
        $settings.Clear()
        $saved.Clear()
    }
}

function Wait-ForBootstrap([System.Diagnostics.Process]$process) {
    $client = [System.Net.Http.HttpClient]::new()
    $client.Timeout = [TimeSpan]::FromSeconds(3)
    $deadline = (Get-Date).AddSeconds(45)
    try {
        while ((Get-Date) -lt $deadline -and -not $process.HasExited) {
            $health = Get-HealthSnapshot $client
            if ($health -and $health.status -eq 'Ready' -and
                $health.database -eq 'Ready' -and $health.databaseName -ceq $databaseName -and
                $health.mode -eq 'Bootstrap' -and $health.mqttBroker -eq 'Disabled' -and
                $health.deviceRegisteredAndActive -eq $true -and
                $health.commandCreationEnabled -eq $false -and $health.commandDispatchEnabled -eq $false -and
                $health.telemetryTopicFilter -ceq $telemetryTopic -and
                $health.acknowledgementSubscriptionEnabled -eq $false) {
                return $health
            }
            Start-Sleep -Seconds 1
        }
        throw 'Bootstrap health did not confirm the exact Fresh E2E DB and disabled command paths; MQTT was not enabled.'
    }
    finally { $client.Dispose() }
}

function Wait-ForOperational([System.Diagnostics.Process]$process) {
    $client = [System.Net.Http.HttpClient]::new()
    $client.Timeout = [TimeSpan]::FromSeconds(3)
    $deadline = (Get-Date).AddSeconds(75)
    $lastHealth = $null
    try {
        while ((Get-Date) -lt $deadline -and -not $process.HasExited) {
            $health = Get-HealthSnapshot $client
            if ($health) {
                $lastHealth = $health
                if ($health.status -eq 'Ready' -and $health.database -eq 'Ready' -and
                    $health.databaseName -ceq $databaseName -and $health.mqttBroker -eq 'Connected' -and
                    $health.mqttHost -ceq $brokerHost -and $health.mqttPort -eq $brokerPort -and
                    $health.mqttUseTls -eq $true -and $health.mqttUsernameIsBackend -eq $true -and
                    $health.telemetryReady -eq $true -and $health.deviceRegisteredAndActive -eq $true -and
                    $health.telemetryTopicFilter -ceq $telemetryTopic -and
                    $health.telemetrySubscription -eq 'GrantedQoS1' -and
                    $health.acknowledgementSubscriptionEnabled -eq $false -and
                    $health.commandCreationEnabled -eq $false -and $health.commandDispatchEnabled -eq $false) {
                    return $health
                }
                if ($health.databaseName -and $health.databaseName -cne $databaseName) {
                    throw 'Runtime health reported a database identity mismatch.'
                }
                if ($health.commandCreationEnabled -eq $true -or $health.commandDispatchEnabled -eq $true) {
                    throw 'Runtime health reported a command path enabled; Backend is being stopped.'
                }
            }
            Start-Sleep -Seconds 1
        }
        $safeStatus = if ($lastHealth) {
            'database=' + $lastHealth.database + '; mqttBroker=' + $lastHealth.mqttBroker +
            '; telemetrySubscription=' + $lastHealth.telemetrySubscription +
            '; telemetryReady=' + $lastHealth.telemetryReady
        } else { 'health endpoint did not respond' }
        throw "Operational Backend did not pass readiness within 75 seconds ($safeStatus)."
    }
    finally { $client.Dispose() }
}

if (-not (Test-Path -LiteralPath $project)) {
    throw 'Web API project was not found; Backend was not started.'
}
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw 'sqlcmd is unavailable; exact Fresh E2E database identity cannot be verified.'
}
$portListeners = @(Get-NetTCPConnection -State Listen -LocalPort 5206 -ErrorAction SilentlyContinue)
if ($portListeners.Count -gt 0) {
    $owners = foreach ($listener in $portListeners) {
        $owner = Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue
        if ($owner) { "$($owner.ProcessName) (PID $($owner.Id))" }
        else { "PID $($listener.OwningProcess) (process name unavailable)" }
    }
    $ownerSummary = ($owners | Sort-Object -Unique) -join ', '
    throw "Port 5206 is already in use by $ownerSummary; no process was stopped or replaced."
}

Invoke-FreshDatabasePreflight
$secrets = Get-ApprovedSecrets
$script:mqttPassword = $secrets.MqttPassword
$script:jwtSecret = $secrets.JwtSecret
$secrets.Clear()
$secrets = $null

# Verify the local ignored firmware config without dumping it or any credential.
$firmwareConfig = Join-Path $repoRoot 'firmware\esp32-controller\telemetry\include\config.h'
if (-not (Test-Path -LiteralPath $firmwareConfig)) {
    $script:mqttPassword = $null; $script:jwtSecret = $null
    throw 'Local ignored firmware config.h is missing; Backend was not started.'
}
$firmwareText = Get-Content -Raw -LiteralPath $firmwareConfig
$firmwareDevice = [regex]::Match($firmwareText, '(?m)^\s*constexpr\s+char\s+DeviceCode\[\]\s*=\s*"([^"]+)"').Groups[1].Value
$firmwareHost = [regex]::Match($firmwareText, '(?m)^\s*constexpr\s+char\s+MqttHost\[\]\s*=\s*"([^"]+)"').Groups[1].Value
$firmwarePort = [regex]::Match($firmwareText, '(?m)constexpr\s+uint16_t\s+MqttPort\s*=\s*(\d+)').Groups[1].Value
if ($firmwareDevice -cne $deviceCode -or $firmwareHost -cne $brokerHost -or $firmwarePort -ne [string]$brokerPort -or
    $firmwareText -notmatch '(?m)constexpr\s+bool\s+TelemetryOnly\s*=\s*true' -or
    $firmwareText -notmatch '(?m)constexpr\s+bool\s+MqttUseTls\s*=\s*true') {
    $firmwareText = $null; $script:mqttPassword = $null; $script:jwtSecret = $null
    throw 'Firmware identity/TLS/TelemetryOnly preflight failed; Backend was not started.'
}
$firmwareText = $null

Write-Output "ReadOnlyPreflight=PASS; database=$databaseName; device=$deviceCode; MQTT credentials present (values hidden); TLS=$brokerPort; commands disabled."
if (-not $OperatorApproved) {
    $script:mqttPassword = $null; $script:jwtSecret = $null
    Write-Output 'Mode=PreflightOnly; no Backend process was started. Rerun with -OperatorApproved only after explicit operator approval.'
    return
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    $script:mqttPassword = $null; $script:jwtSecret = $null
    throw 'dotnet is unavailable; Backend was not started.'
}

# Build current source into a dedicated artifacts directory. No EF migration or
# database update command is invoked by this launcher.
& dotnet build $project --configuration Debug --artifacts-path $buildRoot --nologo
if ($LASTEXITCODE -ne 0) {
    $script:mqttPassword = $null; $script:jwtSecret = $null
    throw 'Isolated Backend build failed; no API process was started.'
}
$builtApiDlls = @(Get-ChildItem -LiteralPath (Join-Path $buildRoot 'bin\SmartFarm.WebAPI\Debug') -Filter 'SmartFarm.WebAPI.dll' -File -Recurse -ErrorAction SilentlyContinue)
if ($builtApiDlls.Count -ne 1) {
    $script:mqttPassword = $null; $script:jwtSecret = $null
    throw 'Isolated build did not produce exactly one Web API assembly; no API process was started.'
}
$apiDll = $builtApiDlls[0].FullName

$runId = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$bootstrap = $null
$operational = $null
try {
    # Stage A proves the effective API database before the app can connect to MQTT.
    $bootstrap = Start-ApiProcess -mqttEnabled $false -clientId "FarmFreshBoot-$runId"
    $bootstrapHealth = Wait-ForBootstrap $bootstrap
    Stop-Process -Id $bootstrap.Id -Force -ErrorAction Stop
    $bootstrap.WaitForExit()
    Start-Sleep -Milliseconds 500
    if (Get-NetTCPConnection -State Listen -LocalPort 5206 -ErrorAction SilentlyContinue) {
        throw 'Bootstrap PID stopped but port 5206 remains occupied; operational MQTT startup aborted.'
    }

    # Stage B connects only for exact-device telemetry; both command paths stay false.
    $operational = Start-ApiProcess -mqttEnabled $true -clientId "FarmFreshRun-$runId"
    $health = Wait-ForOperational $operational
    Write-Output ('Bootstrap=PASS; database=' + $bootstrapHealth.databaseName + '; MQTT=Disabled; commandCreationEnabled=false; commandDispatchEnabled=false.')
    Write-Output ('Operational=PASS; database=' + $health.databaseName + '; MQTT=' + $health.mqttBroker +
        '; telemetrySubscription=' + $health.telemetrySubscription + '; device=' + $deviceCode +
        '; commandCreationEnabled=false; commandDispatchEnabled=false; acknowledgementSubscriptionEnabled=false.')
    Write-Output ('Backend remains running at ' + $baseUrl + '; PID=' + $operational.Id + '.')
}
catch {
    if ($bootstrap -and -not $bootstrap.HasExited) { Stop-Process -Id $bootstrap.Id -Force -ErrorAction SilentlyContinue }
    if ($operational -and -not $operational.HasExited) { Stop-Process -Id $operational.Id -Force -ErrorAction SilentlyContinue }
    throw $_.Exception.Message
}
finally {
    $script:mqttPassword = $null
    $script:jwtSecret = $null
}
