[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$databaseName = 'SmartFarmMini_Phase8_LocalDemo_20261212_A5EB08FF'
$sqlServer = '(localdb)\MSSQLLocalDB'
$dotnet = 'D:\Tools\SmartFarmDotNet10_1016\dotnet.exe'
$tools = 'D:\Tools\SmartFarmDotNet10_1016'
$backendPort = 5287
$proxyPort = 5288
$stateRoot = Join-Path $env:LOCALAPPDATA 'SmartFarmMini\Phase8LocalDemo'
$stateFile = Join-Path $stateRoot 'runtime.json'
$logRoot = Join-Path $env:TEMP ('SmartFarmMini-Phase8-' + [Guid]::NewGuid().ToString('N'))
$snapshotRoot = Join-Path $logRoot 'camera-snapshots'

if (-not (Test-Path -LiteralPath $dotnet)) { throw 'The pinned .NET 10.0.405 executable is missing.' }
if (-not (Test-Path -LiteralPath (Join-Path $root 'backend\SmartFarm.WebAPI\bin\Release\net10.0\SmartFarm.WebAPI.dll'))) { throw 'Release Backend build is missing.' }
if (-not (Test-Path -LiteralPath (Join-Path $root 'frontend\smartfarm-web\dist\index.html'))) { throw 'Production Frontend build is missing.' }
$frontendRoot = Join-Path $root 'frontend\smartfarm-web'
$frontendIndex = Get-Content -Raw -LiteralPath (Join-Path $frontendRoot 'dist\index.html')
$frontendEntry = [regex]::Match($frontendIndex, 'src="/assets/(index-[^"]+\.js)"')
if (-not $frontendEntry.Success) { throw 'Could not identify the production Frontend entry point.' }
$frontendBundle = Get-Content -Raw -LiteralPath (Join-Path $frontendRoot ('dist\assets\' + $frontendEntry.Groups[1].Value))
if (-not $frontendBundle.Contains('configuredBaseUrl:`/`') -or -not $frontendBundle.Contains('requireConfiguredBaseUrl:!0')) {
    throw 'Frontend bundle is not pinned to explicit same-origin E2E API configuration.'
}
if (Test-Path -LiteralPath $stateFile) { throw 'A Phase 8 runtime state file already exists; refusing to overwrite it.' }

$signature = Get-AuthenticodeSignature -LiteralPath $dotnet
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation') { throw 'Pinned .NET executable signature verification failed.' }
$sdkVersion = (& $dotnet --version).Trim()
if ($sdkVersion -ne '10.0.405') { throw 'Pinned SDK version is not 10.0.405.' }
$runtimeList = (& $dotnet --list-runtimes) -join "`n"
if ($runtimeList -notmatch 'Microsoft.AspNetCore.App 10\.0\.16 ' -or $runtimeList -notmatch 'Microsoft\.NETCore\.App 10\.0\.16 ') { throw 'Required patched .NET runtimes 10.0.16 are missing.' }

$expectedMigrationIds = @(
    '20261105051702_InitialCreate_v2', '20261113150000_SensorReadingCompatibilityFix', '20261122120000_AddGoogleAuthColumns',
    '20261124120256_CanonicalSchemaAlignment', '20261124120435_IdentityKeyAndSoftDeleteIndex', '20261124121439_RefreshTokenExpiryInvariant',
    '20261125012849_AddDeviceCommandDispatchLeases', '20261204120000_AddTelemetryAlertResolutionAndActiveIndex',
    '20261205100738_AddCameraMonitoring', '20261207120000_AddManualIrrigationSafety',
    '20261207142449_AddAutomaticIrrigationEvaluationHistory', '20261208082437_AddCameraSnapshotCaptureSource',
    '20261212044010_AddPlantDoctorLocalAi'
)
$migrationSqlIds = ($expectedMigrationIds | ForEach-Object { "N'$_'" }) -join ','
$dbQuery = "SET NOCOUNT ON; SELECT DB_NAME(); SELECT COUNT(*) FROM dbo.__EFMigrationsHistory; SELECT COUNT(DISTINCT MigrationId) FROM dbo.__EFMigrationsHistory WHERE MigrationId IN ($migrationSqlIds); SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0;"
$dbResult = & sqlcmd -S $sqlServer -E -d $databaseName -h -1 -W -Q $dbQuery
if ($LASTEXITCODE -ne 0 -or $dbResult.Count -lt 4 -or $dbResult[0].Trim() -ne $databaseName -or
    $dbResult[1].Trim() -ne '13' -or $dbResult[2].Trim() -ne '13' -or [int]$dbResult[3].Trim() -lt 1) {
    throw 'Disposable demo database identity, exact migration history, or schema preflight failed.'
}

$ollamaListeners = @(Get-NetTCPConnection -State Listen -LocalPort 11434 -ErrorAction SilentlyContinue)
if ($ollamaListeners.Count -ne 1 -or $ollamaListeners[0].LocalAddress -ne '127.0.0.1') { throw 'Ollama is not listening exclusively on loopback.' }
$modelTags = Invoke-RestMethod -Uri 'http://127.0.0.1:11434/api/tags' -TimeoutSec 3
$model = @($modelTags.models | Where-Object { $_.name -eq 'qwen3-vl:2b-instruct-q4_K_M' })
if ($model.Count -ne 1 -or $model[0].digest -ne 'afc393e3572c07db0bc84aa460d928a16c75f3fbb9ca9e0dccc4fbd2dafb573e') { throw 'Pinned local Qwen3-VL 2B model identity did not match.' }

foreach ($port in @($backendPort, $proxyPort)) {
    if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { throw "Port $port is already in use; no process was stopped." }
}

New-Item -ItemType Directory -Force -Path $stateRoot,$logRoot,$snapshotRoot | Out-Null
$secretBytes = New-Object byte[] 48
$rng = New-Object Security.Cryptography.RNGCryptoServiceProvider
try { $rng.GetBytes($secretBytes) } finally { $rng.Dispose() }
$jwtSecret = [Convert]::ToBase64String($secretBytes)
[Array]::Clear($secretBytes, 0, $secretBytes.Length)
$connectionString = "Server=$sqlServer;Database=$databaseName;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"

$environment = @{
    DOTNET_ROOT = $tools
    PATH = "$tools;$env:PATH"
    ASPNETCORE_ENVIRONMENT = 'Testing'
    ASPNETCORE_URLS = "http://127.0.0.1:$backendPort"
    Cors__AllowedOrigins__0 = "http://127.0.0.1:$proxyPort"
    ConnectionStrings__DefaultConnection = $connectionString
    JwtSettings__SecretKey = $jwtSecret
    Mqtt__Enabled = 'false'
    Mqtt__UseTls = 'false'
    Mqtt__CommandDispatchEnabled = 'false'
    Mqtt__AcknowledgementTopicFilter = ''
    Mqtt__TelemetryTopicFilter = ''
    Mqtt__TelemetryDeviceCode = ''
    CommandQueue__CommandCreationEnabled = 'false'
    ManualIrrigation__Enabled = 'false'
    AutomaticIrrigation__EvaluationEnabled = 'false'
    AutomaticIrrigation__DryRun = 'true'
    AutomaticIrrigation__SoilMoistureCalibrationVerified = 'false'
    RuntimeWorkers__EnableInDevelopment = 'false'
    SensorAggregation__Enabled = 'false'
    AlertEngine__Enabled = 'false'
    CameraMonitoring__Enabled = 'true'
    CameraMonitoring__EnableTestProvider = 'true'
    CameraMonitoring__SnapshotStoragePath = $snapshotRoot
    CameraMonitoring__MaxImageBytes = '5242880'
    CameraMonitoring__MaxStorageBytes = '536870912'
    PlantDoctor__Ollama__ModelTag = 'qwen3-vl:2b-instruct-q4_K_M'
    PlantDoctor__Ollama__KeepAliveSeconds = '120'
}

$prior = @{}
foreach ($key in $environment.Keys) {
    $prior[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
    [Environment]::SetEnvironmentVariable($key, [string]$environment[$key], 'Process')
}
try {
    $apiDll = Join-Path $root 'backend\SmartFarm.WebAPI\bin\Release\net10.0\SmartFarm.WebAPI.dll'
    $apiOut = Join-Path $logRoot 'backend.stdout.log'
    $apiErr = Join-Path $logRoot 'backend.stderr.log'
    $apiArgs = '"' + $apiDll + '" --urls "http://127.0.0.1:' + $backendPort + '"'
    $apiProcess = Start-Process -FilePath $dotnet -ArgumentList $apiArgs -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput $apiOut -RedirectStandardError $apiErr
} finally {
    foreach ($key in $environment.Keys) { [Environment]::SetEnvironmentVariable($key, $prior[$key], 'Process') }
    $jwtSecret = $null
}

$ready = $false
for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep -Seconds 1
    try {
        $health = Invoke-RestMethod -Uri "http://127.0.0.1:$backendPort/health/ready" -TimeoutSec 2
        if ($health.databaseName -ne $databaseName -or $health.database -ne 'Ready' -or
            $health.commandCreationEnabled -ne $false -or $health.commandDispatchEnabled -ne $false -or
            $health.acknowledgementSubscriptionEnabled -ne $false -or $health.mqttBroker -ne 'Disabled') {
            throw 'Backend readiness response violated a database or control safety guard.'
        }
        $ready = $true; break
    } catch {
        if ($apiProcess.HasExited) { break }
    }
}
if (-not $ready) {
    if (-not $apiProcess.HasExited) { Stop-Process -Id $apiProcess.Id -Force -ErrorAction SilentlyContinue }
    throw 'Backend did not become Ready on the pinned disposable database. Inspect the sanitized local log files.'
}

$proxyPrior = @{}
$proxyEnvironment = @{}
$proxyProcess = $null
$node = $null
$proxyScript = Join-Path $PSScriptRoot 'proxy.mjs'
$proxyEnvironment = @{
    PHASE8_PROXY_HOST = '127.0.0.1'
    PHASE8_PROXY_PORT = [string]$proxyPort
    PHASE8_BACKEND_PORT = [string]$backendPort
    PHASE8_FRONTEND_DIST = (Join-Path $root 'frontend\smartfarm-web\dist')
}
$proxyPrior = @{}
try {
    $node = (Get-Command node.exe -ErrorAction Stop).Source
    foreach ($key in $proxyEnvironment.Keys) {
        $proxyPrior[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, [string]$proxyEnvironment[$key], 'Process')
    }
    $proxyOut = Join-Path $logRoot 'proxy.stdout.log'
    $proxyErr = Join-Path $logRoot 'proxy.stderr.log'
    $proxyArgs = '"' + $proxyScript + '"'
    $proxyProcess = Start-Process -FilePath $node -ArgumentList $proxyArgs -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput $proxyOut -RedirectStandardError $proxyErr
} catch {
    if (-not $apiProcess.HasExited) { Stop-Process -Id $apiProcess.Id -Force -ErrorAction SilentlyContinue }
    throw
} finally {
    foreach ($key in $proxyPrior.Keys) { [Environment]::SetEnvironmentVariable($key, $proxyPrior[$key], 'Process') }
}

Start-Sleep -Seconds 2
if ($proxyProcess.HasExited) { Stop-Process -Id $apiProcess.Id -Force -ErrorAction SilentlyContinue; throw 'Local proxy exited during startup.' }
try {
    $homeResponse = Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$proxyPort/" -TimeoutSec 5
    $deepLink = Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$proxyPort/plant-doctor" -TimeoutSec 5
    if ($homeResponse.StatusCode -ne 200 -or $deepLink.StatusCode -ne 200 -or $deepLink.Content -notmatch '<div id="root">') {
        throw 'Production frontend or SPA deep-link verification failed.'
    }
} catch {
    if (-not $proxyProcess.HasExited) { Stop-Process -Id $proxyProcess.Id -Force -ErrorAction SilentlyContinue }
    if (-not $apiProcess.HasExited) { Stop-Process -Id $apiProcess.Id -Force -ErrorAction SilentlyContinue }
    throw
}

$state = [pscustomobject]@{
    DatabaseName = $databaseName
    BackendPid = $apiProcess.Id
    ProxyPid = $proxyProcess.Id
    BackendPath = $apiDll
    ProxyPath = $proxyScript
    DotnetPath = $dotnet
    NodePath = $node
    StartedAtUtc = [DateTimeOffset]::UtcNow
    LogDirectory = $logRoot
    SnapshotDirectory = $snapshotRoot
    BackendPort = $backendPort
    ProxyPort = $proxyPort
}
$state | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $stateFile -Encoding UTF8
Write-Output "PHASE8_LOCAL_DEMO_READY database=$databaseName backend=http://127.0.0.1:$backendPort frontend=http://127.0.0.1:$proxyPort"
Write-Output "Runtime state: $stateFile"
Write-Output "Logs: $logRoot"
