#requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$BackendWorker,
    [switch]$FrontendWorker,
    [switch]$PlantDemoWorker
)

# Phase 7 local demo launcher for Windows PowerShell 5.1.
# The database name is intentionally fixed to the verified disposable clone.
$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot
$DatabaseName = 'SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38'
$BackendPort = 5218
$FrontendPort = 5173
$PlantDemoPort = 5293
$ApiBaseUrl = 'http://127.0.0.1:5218'
$TelemetryTopic = 'smartfarm/device/FARM-ESP32-001/telemetry'
$BackendProject = Join-Path $RepoRoot 'backend\SmartFarm.WebAPI\SmartFarm.WebAPI.csproj'
$FrontendRoot = Join-Path $RepoRoot 'frontend\smartfarm-web'
$ViteCli = Join-Path $FrontendRoot 'node_modules\vite\bin\vite.js'
$PlantDemoRoot = Join-Path $RepoRoot 'docs\demo-assets'
$LocalStateRoot = Join-Path $env:LOCALAPPDATA 'SmartFarmMini\Phase7Demo'
$SettingsPath = Join-Path $LocalStateRoot 'settings.json'
$ManifestPath = Join-Path $LocalStateRoot 'processes.json'

function Set-ProcessEnvironmentValue([string]$Name, [string]$Value) {
    [Environment]::SetEnvironmentVariable($Name, $Value, 'Process')
}

function Get-LocalSettings {
    if (-not (Test-Path -LiteralPath $LocalStateRoot)) { New-Item -ItemType Directory -Path $LocalStateRoot -Force | Out-Null }
    if (-not (Test-Path -LiteralPath $SettingsPath)) {
        $settings = [ordered]@{
            AspNetCoreTemp = 'D:\Temp\SmartFarmPhase6_AspNetTemp_20261208'
            SnapshotStorage = 'D:\Temp\SmartFarmPhase6CameraStorage_20261208'
            MinimumFreeCGBeforeStart = 2
            MinimumFreeDGBeforeStart = 5
        }
        $settings | ConvertTo-Json | Set-Content -LiteralPath $SettingsPath -Encoding UTF8
    }
    return (Get-Content -LiteralPath $SettingsPath -Raw | ConvertFrom-Json)
}

function Set-BackendEnvironment {
    $secretPath = Join-Path $env:APPDATA 'Microsoft\UserSecrets\SmartFarm.WebAPI-SmartFarmMini\secrets.json'
    if (-not (Test-Path -LiteralPath $secretPath)) { throw 'Required local User Secrets are unavailable.' }
    $secrets = Get-Content -LiteralPath $secretPath -Raw | ConvertFrom-Json
    $jwtKey = $secrets.'JwtSettings:SecretKey'
    $mqttPassword = $secrets.'Mqtt:BackendE2E:Password'
    if ([string]::IsNullOrWhiteSpace($jwtKey) -or $jwtKey.Length -lt 32 -or [string]::IsNullOrWhiteSpace($mqttPassword)) {
        throw 'Required local User Secrets are missing or invalid.'
    }

    Set-ProcessEnvironmentValue 'ASPNETCORE_ENVIRONMENT' 'Testing'
    Set-ProcessEnvironmentValue 'DOTNET_ENVIRONMENT' 'Testing'
    Set-ProcessEnvironmentValue 'ASPNETCORE_URLS' $ApiBaseUrl
    Set-ProcessEnvironmentValue 'ASPNETCORE_TEMP' $script:DemoSettings.AspNetCoreTemp
    Set-ProcessEnvironmentValue 'ConnectionStrings__DefaultConnection' 'Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38;Integrated Security=True;Connect Timeout=30;TrustServerCertificate=True;MultipleActiveResultSets=True'

    Set-ProcessEnvironmentValue 'Mqtt__Enabled' 'true'
    Set-ProcessEnvironmentValue 'Mqtt__Host' 'w9d01192.ala.asia-southeast1.emqxsl.com'
    Set-ProcessEnvironmentValue 'Mqtt__Port' '8883'
    Set-ProcessEnvironmentValue 'Mqtt__UseTls' 'true'
    Set-ProcessEnvironmentValue 'Mqtt__Username' 'smartfarm_backend'
    Set-ProcessEnvironmentValue 'Mqtt__Password' $mqttPassword
    Set-ProcessEnvironmentValue 'Mqtt__ClientId' 'SmartFarmPhase7_20261208'
    Set-ProcessEnvironmentValue 'Mqtt__CommandDispatchEnabled' 'false'
    Set-ProcessEnvironmentValue 'Mqtt__TelemetryTopicFilter' $TelemetryTopic
    Set-ProcessEnvironmentValue 'Mqtt__TelemetryDeviceCode' 'FARM-ESP32-001'
    Set-ProcessEnvironmentValue 'Mqtt__AcknowledgementTopicFilter' ''
    Set-ProcessEnvironmentValue 'CommandQueue__CommandCreationEnabled' 'false'

    Set-ProcessEnvironmentValue 'CameraMonitoring__Enabled' 'true'
    Set-ProcessEnvironmentValue 'CameraMonitoring__EnableTestProvider' 'true'
    Set-ProcessEnvironmentValue 'CameraMonitoring__SnapshotStoragePath' $script:DemoSettings.SnapshotStorage
    Set-ProcessEnvironmentValue 'RuntimeWorkers__EnableInDevelopment' 'true'
    Set-ProcessEnvironmentValue 'AlertEngine__Enabled' 'true'
    Set-ProcessEnvironmentValue 'SensorAggregation__Enabled' 'true'
    Set-ProcessEnvironmentValue 'AutomaticIrrigation__EvaluationEnabled' 'true'
    Set-ProcessEnvironmentValue 'AutomaticIrrigation__DryRun' 'true'
    Set-ProcessEnvironmentValue 'AutomaticIrrigation__HistoryRetentionDays' '365'
    Set-ProcessEnvironmentValue 'JwtSettings__SecretKey' $jwtKey

    # Keep request/query diagnostics at Warning or above to avoid bearer-token logging.
    Set-ProcessEnvironmentValue 'Logging__LogLevel__Default' 'Warning'
    Set-ProcessEnvironmentValue 'Logging__LogLevel__Microsoft' 'Warning'
    Set-ProcessEnvironmentValue 'Logging__LogLevel__Microsoft.AspNetCore' 'Warning'
    Set-ProcessEnvironmentValue 'Logging__LogLevel__Microsoft.Hosting.Lifetime' 'Warning'
    Set-ProcessEnvironmentValue 'Logging__LogLevel__Microsoft.EntityFrameworkCore' 'Warning'
}

function Invoke-BackendWorker {
    $script:DemoSettings = Get-LocalSettings
    Set-BackendEnvironment
    Push-Location $RepoRoot
    try {
        & dotnet run --no-build --no-launch-profile --project $BackendProject
        exit $LASTEXITCODE
    }
    finally { Pop-Location }
}

function Invoke-FrontendWorker {
    Set-ProcessEnvironmentValue 'VITE_API_BASE_URL' $ApiBaseUrl
    Set-ProcessEnvironmentValue 'VITE_E2E_MODE' 'true'
    Set-ProcessEnvironmentValue 'VITE_CONTROL_DISABLED' 'true'
    Push-Location $FrontendRoot
    try {
        & node $ViteCli --host 127.0.0.1 --port $FrontendPort --strictPort
        exit $LASTEXITCODE
    }
    finally { Pop-Location }
}

function Invoke-PlantDemoWorker {
    Push-Location $PlantDemoRoot
    try {
        & node $ViteCli $PlantDemoRoot --host 127.0.0.1 --port $PlantDemoPort --strictPort
        exit $LASTEXITCODE
    }
    finally { Pop-Location }
}

if ([int]$BackendWorker.IsPresent + [int]$FrontendWorker.IsPresent + [int]$PlantDemoWorker.IsPresent -gt 1) {
    throw 'Select exactly one worker mode.'
}

if ($BackendWorker) { Invoke-BackendWorker }
if ($FrontendWorker) { Invoke-FrontendWorker }
if ($PlantDemoWorker) { Invoke-PlantDemoWorker }

function Assert-LocalSqlIdentity {
    $sqlcmd = Get-Command sqlcmd -ErrorAction SilentlyContinue
    if (-not $sqlcmd) { throw 'sqlcmd is required for read-only database preflight.' }
    $identity = @(& $sqlcmd.Source -S '(localdb)\MSSQLLocalDB' -E -d $DatabaseName -h -1 -W -b -Q 'SET NOCOUNT ON; SELECT DB_NAME();')
    if ($LASTEXITCODE -ne 0 -or (($identity -join '').Trim() -cne $DatabaseName)) {
        throw 'Database identity preflight failed; no service was started.'
    }

    $expected = @(
        '20261105051702_InitialCreate_v2',
        '20261113150000_SensorReadingCompatibilityFix',
        '20261122120000_AddGoogleAuthColumns',
        '20261124120256_CanonicalSchemaAlignment',
        '20261124120435_IdentityKeyAndSoftDeleteIndex',
        '20261124121439_RefreshTokenExpiryInvariant',
        '20261125012849_AddDeviceCommandDispatchLeases',
        '20261204120000_AddTelemetryAlertResolutionAndActiveIndex',
        '20261205100738_AddCameraMonitoring',
        '20261207120000_AddManualIrrigationSafety',
        '20261207142449_AddAutomaticIrrigationEvaluationHistory',
        '20261208082437_AddCameraSnapshotCaptureSource'
    )
    $history = @(& $sqlcmd.Source -S '(localdb)\MSSQLLocalDB' -E -d $DatabaseName -h -1 -W -b -Q 'SET NOCOUNT ON; SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;') |
        ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ }
    if ($LASTEXITCODE -ne 0 -or $history.Count -ne 12) { throw 'Expected exactly 12 migration records; no service was started.' }
    for ($i = 0; $i -lt $expected.Count; $i++) {
        if ($history[$i] -cne $expected[$i]) { throw 'Migration history differs from the verified 12-migration demo schema.' }
    }

    $snapshotNames = @(& $sqlcmd.Source -S '(localdb)\MSSQLLocalDB' -E -d $DatabaseName -h -1 -W -b -Q "SET NOCOUNT ON; SELECT StorageFileName FROM dbo.CameraSnapshots WHERE CaptureSource=N'SCREEN_CAPTURE';") |
        ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ }
    if ($LASTEXITCODE -ne 0) { throw 'Snapshot metadata preflight failed.' }
    foreach ($name in $snapshotNames) {
        if ((Split-Path -Leaf $name) -cne $name -or -not (Test-Path -LiteralPath (Join-Path $script:DemoSettings.SnapshotStorage $name) -PathType Leaf)) {
            throw 'A database-referenced demo snapshot is missing from the configured storage path.'
        }
    }
}

function Assert-PortFree([int]$Port) {
    $listeners = @(Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue)
    if ($listeners.Count -gt 0) { throw "Port $Port is already in use; no process will be terminated." }
}

function Get-ProcessStartUtc([int]$Id) {
    $p = Get-Process -Id $Id -ErrorAction Stop
    return $p.StartTime.ToUniversalTime().ToString('o')
}

function Save-Manifest($Workers) {
    $allProcesses = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue)
    foreach ($worker in $Workers) {
        $records = New-Object System.Collections.ArrayList
        $queue = New-Object System.Collections.Queue
        $queue.Enqueue(@{ Id = [int]$worker.Pid; Depth = 0 })
        $seen = @{}
        while ($queue.Count -gt 0) {
            $current = $queue.Dequeue()
            if ($seen.ContainsKey([string]$current.Id)) { continue }
            $seen[[string]$current.Id] = $true
            $proc = $allProcesses | Where-Object { $_.ProcessId -eq $current.Id } | Select-Object -First 1
            if (-not $proc) { continue }
            $startUtc = $null
            try { $startUtc = (Get-Process -Id $current.Id -ErrorAction Stop).StartTime.ToUniversalTime().ToString('o') } catch { }
            if ($startUtc) {
                [void]$records.Add([pscustomobject]@{
                    Pid = [int]$current.Id
                    ParentPid = [int]$proc.ParentProcessId
                    Depth = [int]$current.Depth
                    Name = [string]$proc.Name
                    StartUtc = $startUtc
                    CommandLine = [string]$proc.CommandLine
                })
            }
            foreach ($child in @($allProcesses | Where-Object { $_.ParentProcessId -eq $current.Id })) {
                $queue.Enqueue(@{ Id = [int]$child.ProcessId; Depth = ([int]$current.Depth + 1) })
            }
        }
        $worker | Add-Member -MemberType NoteProperty -Name ProcessRecords -Value @($records.ToArray()) -Force
    }
    $payload = [ordered]@{
        DatabaseName = $DatabaseName
        CreatedUtc = [DateTime]::UtcNow.ToString('o')
        State = 'Running'
        Workers = @($Workers)
    }
    $payload | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $ManifestPath -Encoding UTF8
}

function Start-Worker([string]$Role, [string]$Switch, [int]$Port, [string]$LogStem) {
    $powershellExe = Join-Path $PSHOME 'powershell.exe'
    $args = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -$Switch"
    $stamp = [DateTime]::UtcNow.ToString('yyyyMMdd_HHmmss_fff')
    $stdout = Join-Path $LocalStateRoot ($LogStem + '_' + $stamp + '.stdout.log')
    $stderr = Join-Path $LocalStateRoot ($LogStem + '_' + $stamp + '.stderr.log')
    $proc = Start-Process -FilePath $powershellExe -ArgumentList $args -WorkingDirectory $RepoRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    return [pscustomobject]@{ Role = $Role; Port = $Port; Pid = $proc.Id; StartUtc = (Get-ProcessStartUtc $proc.Id); ModeSwitch = $Switch; Stdout = $stdout; Stderr = $stderr }
}

function Get-Health {
    return Invoke-RestMethod -Uri ($ApiBaseUrl + '/health/ready') -TimeoutSec 4
}

function Test-BackendHealthSafety([object]$Health) {
    return ($Health -and $Health.status -eq 'Ready' -and $Health.database -eq 'Ready' -and $Health.databaseName -ceq $DatabaseName -and
        $Health.mqttBroker -eq 'Connected' -and $Health.mqttPort -eq 8883 -and $Health.mqttUseTls -eq $true -and
        $Health.mqttUsernameIsBackend -eq $true -and
        $Health.telemetryTopicFilter -ceq $TelemetryTopic -and $Health.telemetrySubscription -eq 'GrantedQoS1' -and
        $Health.deviceRegisteredAndActive -eq $true -and $Health.telemetryReady -eq $true -and
        $Health.commandCreationEnabled -eq $false -and $Health.commandDispatchEnabled -eq $false -and
        $Health.acknowledgementSubscriptionEnabled -eq $false -and
        $Health.alertEngineStatus -eq 'Enabled' -and $Health.sensorAggregationStatus -eq 'Enabled')
}

$script:DemoSettings = Get-LocalSettings
foreach ($path in @($script:DemoSettings.AspNetCoreTemp, $script:DemoSettings.SnapshotStorage)) {
    if (-not ([string]$path).StartsWith('D:\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Temporary and snapshot storage paths must remain on drive D:.' }
    if (-not (Test-Path -LiteralPath $path)) { New-Item -ItemType Directory -Path $path -Force | Out-Null }
}

$driveC = Get-PSDrive -Name C -ErrorAction Stop
$driveD = Get-PSDrive -Name D -ErrorAction Stop
$requiredC = [double]$script:DemoSettings.MinimumFreeCGBeforeStart * 1GB
$requiredD = [double]$script:DemoSettings.MinimumFreeDGBeforeStart * 1GB
if ($driveC.Free -lt $requiredC) { throw 'C: free space is below the configured LocalDB safety minimum; no service was started.' }
if ($driveD.Free -lt $requiredD) { throw 'D: free space is below the configured temp/snapshot storage minimum; no service was started.' }

if (-not (Test-Path -LiteralPath $BackendProject) -or -not (Test-Path -LiteralPath $ViteCli) -or -not (Test-Path -LiteralPath (Join-Path $PlantDemoRoot 'screen-capture-plant-demo.html'))) {
    throw 'A required project entry point is missing.'
}
$null = Get-LocalSettings
Assert-LocalSqlIdentity
foreach ($port in @($BackendPort, $FrontendPort, $PlantDemoPort)) { Assert-PortFree $port }

if (Test-Path -LiteralPath $ManifestPath) {
    $old = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
    if ($old.State -eq 'Running') { throw 'A Phase 7 demo manifest already exists; run the shutdown script or inspect it before starting another instance.' }
}

$null = Get-Command dotnet -ErrorAction Stop
$null = Get-Command node -ErrorAction Stop
New-Item -ItemType Directory -Path $LocalStateRoot -Force | Out-Null
$workers = @()

try {
    $workers += Start-Worker 'Backend' 'BackendWorker' $BackendPort 'backend'
    Save-Manifest $workers

    $health = $null
    $healthReady = $false
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $health = Get-Health
            if (Test-BackendHealthSafety $health) { $healthReady = $true; break }
        }
        catch { }
        Start-Sleep -Seconds 2
    }
    if (-not $healthReady) {
        throw 'Backend health/safety preflight failed; aborting startup.'
    }

    $workers += Start-Worker 'Frontend' 'FrontendWorker' $FrontendPort 'frontend'
    Save-Manifest $workers
    $workers += Start-Worker 'PlantDemo' 'PlantDemoWorker' $PlantDemoPort 'plant-demo'
    Save-Manifest $workers

    $webDeadline = [DateTime]::UtcNow.AddSeconds(30)
    $frontendOk = $false
    while ([DateTime]::UtcNow -lt $webDeadline) {
        try {
            $rootResponse = Invoke-WebRequest -Uri 'http://127.0.0.1:5173/' -UseBasicParsing -TimeoutSec 4
            $dashResponse = Invoke-WebRequest -Uri 'http://127.0.0.1:5173/dashboard' -UseBasicParsing -TimeoutSec 4
            if ($rootResponse.StatusCode -eq 200 -and $dashResponse.StatusCode -eq 200 -and $dashResponse.Content.Contains('<div id="root">')) { $frontendOk = $true; break }
        } catch { Start-Sleep -Seconds 2 }
    }
    if (-not $frontendOk) { throw 'Frontend SPA preflight failed.' }

    $plantReady = $false
    $plantDeadline = [DateTime]::UtcNow.AddSeconds(30)
    while ([DateTime]::UtcNow -lt $plantDeadline) {
        try {
            $plantResponse = Invoke-WebRequest -Uri 'http://127.0.0.1:5293/screen-capture-plant-demo.html' -UseBasicParsing -TimeoutSec 4
            if ($plantResponse.StatusCode -eq 200 -and $plantResponse.Content.Contains('Smart Farm plant demo source')) { $plantReady = $true; break }
        }
        catch { }
        Start-Sleep -Seconds 2
    }
    if (-not $plantReady) { throw 'Local plant demo source failed its HTTP readiness check.' }

    Save-Manifest $workers
    Write-Output 'Phase 7 demo started. Backend, Frontend and plant demo source passed preflight. Credentials were not displayed.'
    Write-Output ('Available space before startup — C: {0:N2} GB; D: {1:N2} GB.' -f ($driveC.Free / 1GB), ($driveD.Free / 1GB))
    Write-Output 'Frontend: http://127.0.0.1:5173 | Backend health: http://127.0.0.1:5218/health/ready | Plant source: http://127.0.0.1:5293/screen-capture-plant-demo.html'
}
catch {
    Save-Manifest $workers
    Write-Error $_.Exception.Message
    $shutdown = Join-Path $PSScriptRoot 'Stop_Phase7_Demo.ps1'
    if (Test-Path -LiteralPath $shutdown) { & $shutdown }
    exit 1
}
