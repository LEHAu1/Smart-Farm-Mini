[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^SmartFarmMini_Phase9_Demo_[0-9A-Fa-f]{8}$')]
    [string]$DatabaseName,
    [switch]$ApplyMigrations
)

$ErrorActionPreference = 'Stop'
$sqlServer = '(localdb)\MSSQLLocalDB'
$dotnet = 'D:\Tools\SmartFarmDotNet10_1016\dotnet.exe'
$efTool = 'D:\Tools\SmartFarmDotNet10_1016\phase9-tools\dotnet-ef.exe'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$expectedMigrationIds = @(
    '20261105051702_InitialCreate_v2', '20261113150000_SensorReadingCompatibilityFix', '20261122120000_AddGoogleAuthColumns',
    '20261124120256_CanonicalSchemaAlignment', '20261124120435_IdentityKeyAndSoftDeleteIndex', '20261124121439_RefreshTokenExpiryInvariant',
    '20261125012849_AddDeviceCommandDispatchLeases', '20261204120000_AddTelemetryAlertResolutionAndActiveIndex',
    '20261205100738_AddCameraMonitoring', '20261207120000_AddManualIrrigationSafety',
    '20261207142449_AddAutomaticIrrigationEvaluationHistory', '20261208082437_AddCameraSnapshotCaptureSource',
    '20261212044010_AddPlantDoctorLocalAi'
)

function Assert-LocalDbInstanceIdentity([string]$SqlServerName) {
    if (-not (Get-Command sqllocaldb -ErrorAction SilentlyContinue)) { throw 'sqllocaldb is required to validate the logical LocalDB instance.' }
    $infoLines = @(& sqllocaldb info MSSQLLocalDB)
    if ($LASTEXITCODE -ne 0) { throw 'Unable to inspect LocalDB instance MSSQLLocalDB.' }
    $info = $infoLines -join "`n"
    $nameMatch = [regex]::Match($info, '(?m)^Name:\s*(.*?)\s*$')
    $ownerMatch = [regex]::Match($info, '(?m)^Owner:\s*(.*?)\s*$')
    $stateMatch = [regex]::Match($info, '(?m)^State:\s*(.*?)\s*$')
    $pipeMatch = [regex]::Match($info, '(?m)^Instance pipe name:\s*(.*?)\s*$')
    $currentOwner = (& whoami).Trim()
    $sqlInstanceMatch = [regex]::Match($SqlServerName, '\\(LOCALDB#[A-F0-9]+)$', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
    $pipeInstanceMatch = [regex]::Match($pipeMatch.Groups[1].Value, '(LOCALDB#[A-F0-9]+)', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
    if (-not $nameMatch.Success -or $nameMatch.Groups[1].Value -ne 'MSSQLLocalDB' -or
        -not $ownerMatch.Success -or $ownerMatch.Groups[1].Value -ine $currentOwner -or
        -not $stateMatch.Success -or $stateMatch.Groups[1].Value -ne 'Running' -or
        -not $pipeMatch.Success -or -not $sqlInstanceMatch.Success -or -not $pipeInstanceMatch.Success -or
        $sqlInstanceMatch.Groups[1].Value -ine $pipeInstanceMatch.Groups[1].Value) {
        throw 'LocalDB logical instance, owner, running state, or SQL pipe identity did not match.'
    }
}

if (-not $ApplyMigrations) { throw 'Fail closed: pass -ApplyMigrations after reviewing this script and the exact new database name.' }
if (-not (Test-Path -LiteralPath $dotnet)) { throw 'Pinned .NET SDK executable is missing.' }
if (-not (Test-Path -LiteralPath $efTool)) { throw 'Pinned EF CLI 10.0.16 is missing from the Phase 9 local tool path.' }
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { throw 'sqlcmd is required for database identity and nonexistence checks.' }
if ((& $dotnet --version).Trim() -ne '10.0.405') { throw 'Pinned SDK must be 10.0.405.' }
$runtimeText = (& $dotnet --list-runtimes) -join "`n"
if ($runtimeText -notmatch 'Microsoft\.AspNetCore\.App 10\.0\.16 ' -or $runtimeText -notmatch 'Microsoft\.NETCore\.App 10\.0\.16 ') { throw 'Patched .NET 10.0.16 runtimes are required.' }
$efVersion = (& $efTool --version 2>&1 | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $efVersion -notmatch '10\.0\.16') { throw 'EF CLI 10.0.16 is required and must be available before creating the database.' }

$master = & sqlcmd -S $sqlServer -E -d master -h -1 -W -Q "SET NOCOUNT ON; SELECT @@SERVERNAME; SELECT DB_NAME(); SELECT COUNT(*) FROM sys.databases WHERE name=N'$DatabaseName';"
if ($LASTEXITCODE -ne 0 -or $master.Count -lt 3 -or $master[1].Trim() -ne 'master' -or $master[2].Trim() -ne '0') {
    throw 'SQL instance identity is not the expected LocalDB master context, or the target database already exists.'
}
Assert-LocalDbInstanceIdentity $master[0].Trim()

$createSql = "CREATE DATABASE [$DatabaseName];"
if (-not $PSCmdlet.ShouldProcess("$sqlServer.$DatabaseName", 'Create a new empty Phase 9 disposable demo database')) { return }
$created = & sqlcmd -S $sqlServer -E -d master -b -Q $createSql
if ($LASTEXITCODE -ne 0) { throw 'Creating the new isolated demo database failed.' }

$connection = "Server=$sqlServer;Database=$DatabaseName;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
$priorConnection = [Environment]::GetEnvironmentVariable('ConnectionStrings__DefaultConnection', 'Process')
$priorEnvironment = [Environment]::GetEnvironmentVariable('ASPNETCORE_ENVIRONMENT', 'Process')
$priorMqtt = [Environment]::GetEnvironmentVariable('Mqtt__Enabled', 'Process')
$priorDispatch = [Environment]::GetEnvironmentVariable('Mqtt__CommandDispatchEnabled', 'Process')
$priorCreation = [Environment]::GetEnvironmentVariable('CommandQueue__CommandCreationEnabled', 'Process')
$priorAck = [Environment]::GetEnvironmentVariable('Mqtt__AcknowledgementTopicFilter', 'Process')
$priorPlantImage = [Environment]::GetEnvironmentVariable('PlantDoctor__Release__EnableImageAssessment', 'Process')
$priorPlantChat = [Environment]::GetEnvironmentVariable('PlantDoctor__Release__EnableChat', 'Process')
$priorRegistration = [Environment]::GetEnvironmentVariable('Authentication__RegistrationEnabled', 'Process')
$priorAutoEval = [Environment]::GetEnvironmentVariable('AutomaticIrrigation__EvaluationEnabled', 'Process')
$priorAutoDryRun = [Environment]::GetEnvironmentVariable('AutomaticIrrigation__DryRun', 'Process')
$priorManualIrrigation = [Environment]::GetEnvironmentVariable('ManualIrrigation__Enabled', 'Process')
$priorDotnetRoot = [Environment]::GetEnvironmentVariable('DOTNET_ROOT', 'Process')
$priorPath = [Environment]::GetEnvironmentVariable('PATH', 'Process')
try {
    $env:DOTNET_ROOT = Split-Path -Parent $dotnet
    $env:PATH = "$(Split-Path -Parent $dotnet);$env:PATH"
    $env:ConnectionStrings__DefaultConnection = $connection
    $env:ASPNETCORE_ENVIRONMENT = 'Testing'
    $env:Mqtt__Enabled = 'false'
    $env:Mqtt__CommandDispatchEnabled = 'false'
    $env:CommandQueue__CommandCreationEnabled = 'false'
    $env:Mqtt__AcknowledgementTopicFilter = ''
    $env:PlantDoctor__Release__EnableImageAssessment = 'false'
    $env:PlantDoctor__Release__EnableChat = 'false'
    $env:Authentication__RegistrationEnabled = 'false'
    $env:AutomaticIrrigation__EvaluationEnabled = 'false'
    $env:AutomaticIrrigation__DryRun = 'true'
    $env:ManualIrrigation__Enabled = 'false'
    Push-Location $repoRoot
    try {
        & $efTool database update --project backend/SmartFarm.Infrastructure/SmartFarm.Infrastructure.csproj --startup-project backend/SmartFarm.WebAPI/SmartFarm.WebAPI.csproj --connection $connection
        if ($LASTEXITCODE -ne 0) { throw 'EF Core migration application failed. The newly created database is retained for inspection; this script will not drop it.' }
    } finally { Pop-Location }
} finally {
    [Environment]::SetEnvironmentVariable('ConnectionStrings__DefaultConnection', $priorConnection, 'Process')
    [Environment]::SetEnvironmentVariable('ASPNETCORE_ENVIRONMENT', $priorEnvironment, 'Process')
    [Environment]::SetEnvironmentVariable('Mqtt__Enabled', $priorMqtt, 'Process')
    [Environment]::SetEnvironmentVariable('Mqtt__CommandDispatchEnabled', $priorDispatch, 'Process')
    [Environment]::SetEnvironmentVariable('CommandQueue__CommandCreationEnabled', $priorCreation, 'Process')
    [Environment]::SetEnvironmentVariable('Mqtt__AcknowledgementTopicFilter', $priorAck, 'Process')
    [Environment]::SetEnvironmentVariable('PlantDoctor__Release__EnableImageAssessment', $priorPlantImage, 'Process')
    [Environment]::SetEnvironmentVariable('PlantDoctor__Release__EnableChat', $priorPlantChat, 'Process')
    [Environment]::SetEnvironmentVariable('Authentication__RegistrationEnabled', $priorRegistration, 'Process')
    [Environment]::SetEnvironmentVariable('AutomaticIrrigation__EvaluationEnabled', $priorAutoEval, 'Process')
    [Environment]::SetEnvironmentVariable('AutomaticIrrigation__DryRun', $priorAutoDryRun, 'Process')
    [Environment]::SetEnvironmentVariable('ManualIrrigation__Enabled', $priorManualIrrigation, 'Process')
    [Environment]::SetEnvironmentVariable('DOTNET_ROOT', $priorDotnetRoot, 'Process')
    [Environment]::SetEnvironmentVariable('PATH', $priorPath, 'Process')
    $connection = $null
}

$expectedSqlIds = ($expectedMigrationIds | ForEach-Object { "N'$_'" }) -join ','
$verifySql = "SET NOCOUNT ON; SELECT @@SERVERNAME; SELECT DB_NAME(); SELECT COUNT(*) FROM dbo.__EFMigrationsHistory; SELECT COUNT(DISTINCT MigrationId) FROM dbo.__EFMigrationsHistory WHERE MigrationId IN ($expectedSqlIds); SELECT COUNT(*) FROM dbo.DeviceCommands; SELECT COUNT(*) FROM dbo.PlantDoctorScans; SELECT COUNT(*) FROM dbo.PlantDoctorChatMessages;"
$verified = & sqlcmd -S $sqlServer -E -d $DatabaseName -h -1 -W -Q $verifySql
if ($LASTEXITCODE -ne 0 -or $verified.Count -lt 7 -or $verified[1].Trim() -ne $DatabaseName -or
    $verified[2].Trim() -ne '13' -or $verified[3].Trim() -ne '13' -or $verified[4].Trim() -ne '0' -or $verified[5].Trim() -ne '0' -or $verified[6].Trim() -ne '0') {
    throw 'Post-migration instance/database/history/empty-command-and-AI-history verification failed. The isolated database remains for inspection.'
}
Assert-LocalDbInstanceIdentity $verified[0].Trim()

Write-Output "PHASE9_DISPOSABLE_DATABASE_READY name=$DatabaseName instance=$($master[0].Trim()) migrations=13 mqtt=disabled commandCreation=disabled commandDispatch=disabled ack=disabled"
