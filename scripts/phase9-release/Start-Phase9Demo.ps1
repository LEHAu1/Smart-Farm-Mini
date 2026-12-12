[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9a-f]{40}$')]
    [string]$ReleaseSha,
    [Parameter(Mandatory)]
    [ValidatePattern('^SmartFarmMini_Phase9_Demo_[0-9A-Fa-f]{8}$')]
    [string]$DatabaseName,
    [switch]$TrustCloudflareClientIp,
    [string]$PublicOrigin,
    [ValidateSet('B')]
    [string]$ReleaseMode = 'B'
)
$ErrorActionPreference = 'Stop'
$dotnet = 'D:\Tools\SmartFarmDotNet10_1016\dotnet.exe'
$tools = Split-Path -Parent $dotnet
$node = (Get-Command node.exe -ErrorAction Stop).Source
$homeRoot = Join-Path $env:LOCALAPPDATA 'SmartFarmMini\Phase9'
$releaseRoot = Join-Path $homeRoot "releases\$ReleaseSha"
$dataRoot = Join-Path $homeRoot 'data'
$stateFile = Join-Path $homeRoot 'runtime.json'
$lockFile = Join-Path $homeRoot 'startup.lock'
$backendPort = 5291
$proxyPort = 5290
$sqlServer = '(localdb)\MSSQLLocalDB'
$jwtSecret = [Environment]::GetEnvironmentVariable('SMARTFARM_PHASE9_JWT_SECRET','User')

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

function Write-RuntimeState($Value) {
    $temporary = "$stateFile.$([guid]::NewGuid().ToString('N')).tmp"
    $json = $Value | ConvertTo-Json -Depth 7
    [IO.File]::WriteAllText($temporary, $json, (New-Object System.Text.UTF8Encoding($false)))
    if (Test-Path -LiteralPath $stateFile) {
        $backup = "$stateFile.$([guid]::NewGuid().ToString('N')).bak"
        try { [IO.File]::Replace($temporary, $stateFile, $backup) }
        finally { Remove-Item -LiteralPath $backup -Force -ErrorAction SilentlyContinue }
    }
    else { [IO.File]::Move($temporary, $stateFile) }
}

function Convert-ProcessCreationTimeToUtc($Value) {
    if ($Value -is [DateTime]) { return $Value.ToUniversalTime() }
    return [Management.ManagementDateTimeConverter]::ToDateTime([string]$Value).ToUniversalTime()
}

function Convert-RecordedCreationTimeToUtc($Value) {
    if ($Value -is [DateTime]) { return $Value.ToUniversalTime() }
    return [DateTimeOffset]::Parse([string]$Value).UtcDateTime
}

function Get-StartedIdentity($Process, [string]$ExpectedExe, [string]$ExpectedArgument) {
    $started = $Process.StartTime.ToUniversalTime().ToString('o')
    $record = [ordered]@{ pid=$Process.Id; createdUtc=$started; exe=$ExpectedExe; expectedArgument=$ExpectedArgument; commandLine=$null }
    $cim = Get-CimInstance Win32_Process -Filter "ProcessId = $($Process.Id)" -ErrorAction SilentlyContinue
    if ($null -ne $cim -and $cim.ExecutablePath -eq $ExpectedExe -and $cim.CommandLine -like "*$ExpectedArgument*") {
        $record.commandLine = $cim.CommandLine
    }
    return $record
}

function Stop-RecordedProcess($Entry, [string]$Reason) {
    if ($null -eq $Entry -or $null -eq $Entry.pid) { return 'No PID recorded.' }
    $cim = Get-CimInstance Win32_Process -Filter "ProcessId = $([int]$Entry.pid)" -ErrorAction SilentlyContinue
    if ($null -eq $cim) { return 'Process already exited.' }
    $processCreated = Convert-ProcessCreationTimeToUtc $cim.CreationDate
    $recordedCreated = Convert-RecordedCreationTimeToUtc $Entry.createdUtc
    if ($cim.ExecutablePath -ne $Entry.exe -or [Math]::Abs(($processCreated-$recordedCreated).TotalSeconds) -gt 2 -or
        [string]::IsNullOrWhiteSpace([string]$Entry.commandLine) -or $cim.CommandLine -ne $Entry.commandLine -or
        $cim.CommandLine -notlike "*$($Entry.expectedArgument)*") {
        throw "Refusing to stop PID $($Entry.pid): executable, creation time or command line does not match the saved launch identity."
    }
    $process = Get-Process -Id ([int]$Entry.pid) -ErrorAction Stop
    $gracefulSent = $false
    try { $gracefulSent = [bool]$process.CloseMainWindow() } catch { $gracefulSent = $false }
    if ($gracefulSent -and $process.WaitForExit(8000)) { return "Graceful close completed (PID $($Entry.pid))." }
    # Console-only hidden child processes have no window to receive CloseMainWindow.
    # Force is a last resort after re-reading and matching the full saved identity.
    $verify = Get-CimInstance Win32_Process -Filter "ProcessId = $([int]$Entry.pid)" -ErrorAction SilentlyContinue
    if ($null -eq $verify) { return "Exited during graceful-close wait (PID $($Entry.pid))." }
    if ($verify.ExecutablePath -ne $Entry.exe -or $verify.CommandLine -ne $Entry.commandLine -or
        [Math]::Abs(((Convert-ProcessCreationTimeToUtc $verify.CreationDate)-$recordedCreated).TotalSeconds) -gt 2) {
        throw "Process identity changed while stopping PID $($Entry.pid); refusing force termination."
    }
    Stop-Process -Id ([int]$Entry.pid) -Force -ErrorAction Stop
    return "Graceful close unavailable or timed out; force-stopped verified owned PID $($Entry.pid). Reason=$Reason"
}

if ($ReleaseMode -ne 'B') { throw 'Release A is disabled: real-image grounding has not passed independent acceptance.' }
if ($DatabaseName -ine 'SmartFarmMini_Phase9_Demo_9C4F18A2') { throw 'This Phase 10 Release B launcher is pinned to the sanitized, restored demo clone only.' }
if ($TrustCloudflareClientIp -and [string]::IsNullOrWhiteSpace($PublicOrigin)) { throw 'Trusted Cloudflare mode requires the exact approved public HTTPS origin.' }
if (-not $TrustCloudflareClientIp -and -not [string]::IsNullOrWhiteSpace($PublicOrigin)) { throw 'PublicOrigin is accepted only when trusted Cloudflare mode is explicitly enabled.' }
if ($TrustCloudflareClientIp) {
    $parsedPublicOrigin = $null
    if (-not [Uri]::TryCreate($PublicOrigin,[UriKind]::Absolute,[ref]$parsedPublicOrigin) -or
        $parsedPublicOrigin.Scheme -ne 'https' -or $parsedPublicOrigin.AbsoluteUri.TrimEnd('/') -ne $PublicOrigin.TrimEnd('/') -or
        $parsedPublicOrigin.UserInfo -or $parsedPublicOrigin.Query -or $parsedPublicOrigin.Fragment -or
        $parsedPublicOrigin.AbsolutePath -ne '/') { throw 'PublicOrigin must be one canonical HTTPS origin without credentials, path or query.' }
}
if ([string]::IsNullOrWhiteSpace($jwtSecret) -or $jwtSecret.Length -lt 64) { throw 'Set a strong SMARTFARM_PHASE9_JWT_SECRET in the user environment; its value is never displayed.' }
if (-not (Test-Path -LiteralPath $dotnet)) { throw 'Pinned SDK executable is missing.' }
if ((& $dotnet --version).Trim() -ne '10.0.405') { throw 'Pinned SDK version mismatch.' }
if (-not (Test-Path -LiteralPath $releaseRoot)) { throw 'Immutable release directory not found.' }
if (Test-Path -LiteralPath $stateFile) { throw 'Runtime state exists. Inspect exact process identity before manual recovery; state is not overwritten.' }
$manifest = Get-Content -Raw -LiteralPath (Join-Path $releaseRoot 'release-manifest.json') | ConvertFrom-Json
if ($manifest.commitSha -ne $ReleaseSha -or $manifest.releaseMode -ne 'B') { throw 'Release manifest identity or mode mismatch.' }
foreach ($item in $manifest.files) {
    $candidate = [IO.Path]::GetFullPath((Join-Path $releaseRoot $item.path.Replace('/','\')))
    if (-not $candidate.StartsWith($releaseRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Manifest path escapes immutable release root.' }
    if (-not (Test-Path -LiteralPath $candidate -PathType Leaf) -or (Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash.ToLowerInvariant() -ne $item.sha256) { throw "Immutable release file verification failed: $($item.path)" }
}
$apiDll = Join-Path $releaseRoot 'backend\SmartFarm.WebAPI.dll'
$proxyScript = Join-Path $releaseRoot 'proxy.mjs'
$frontendDist = Join-Path $releaseRoot 'frontend'
if (!(Test-Path -LiteralPath $apiDll) -or !(Test-Path -LiteralPath $proxyScript) -or !(Test-Path -LiteralPath (Join-Path $frontendDist 'index.html'))) { throw 'Release package is incomplete.' }

$migrations = @('20261105051702_InitialCreate_v2','20261113150000_SensorReadingCompatibilityFix','20261122120000_AddGoogleAuthColumns','20261124120256_CanonicalSchemaAlignment','20261124120435_IdentityKeyAndSoftDeleteIndex','20261124121439_RefreshTokenExpiryInvariant','20261125012849_AddDeviceCommandDispatchLeases','20261204120000_AddTelemetryAlertResolutionAndActiveIndex','20261205100738_AddCameraMonitoring','20261207120000_AddManualIrrigationSafety','20261207142449_AddAutomaticIrrigationEvaluationHistory','20261208082437_AddCameraSnapshotCaptureSource','20261212044010_AddPlantDoctorLocalAi')
$idList = ($migrations | ForEach-Object { "N'$_'" }) -join ','
$preflight = & sqlcmd -S $sqlServer -E -d $DatabaseName -h -1 -W -Q "SET NOCOUNT ON; SELECT @@SERVERNAME; SELECT DB_NAME(); SELECT COUNT(*) FROM dbo.__EFMigrationsHistory; SELECT COUNT(DISTINCT MigrationId) FROM dbo.__EFMigrationsHistory WHERE MigrationId IN ($idList); SELECT COUNT(*) FROM dbo.DeviceCommands; SELECT COUNT(*) FROM dbo.PlantDoctorScans; SELECT COUNT(*) FROM dbo.PlantDoctorChatMessages;"
if ($LASTEXITCODE -ne 0 -or $preflight.Count -lt 7 -or $preflight[1].Trim() -ne $DatabaseName -or $preflight[2].Trim() -ne '13' -or $preflight[3].Trim() -ne '13' -or $preflight[4].Trim() -ne '0' -or $preflight[5].Trim() -ne '0' -or $preflight[6].Trim() -ne '0') { throw 'Exact LocalDB identity, 13 migration records, empty command table and empty Plant Doctor history preflight failed.' }
Assert-LocalDbInstanceIdentity $preflight[0].Trim()
foreach ($port in @($backendPort,$proxyPort)) { if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { throw "Port $port occupied; no process was stopped." } }

$lock = $null
try {
    $lock = [IO.File]::Open($lockFile,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    $lock.SetLength(0)
    $lockWriter = New-Object IO.StreamWriter($lock)
    $lockWriter.WriteLine("pid=$PID utc=$([DateTimeOffset]::UtcNow.ToString('o'))")
    $lockWriter.Flush()
    $lock.Position = 0
}
catch { throw 'Could not obtain single-instance startup lock.' }
try {
    New-Item -ItemType Directory -Path $dataRoot,(Join-Path $dataRoot 'snapshots'),(Join-Path $dataRoot 'logs') -Force | Out-Null
    $runId = [guid]::NewGuid().ToString('N')
    $logsRoot = Join-Path $dataRoot 'logs'
    $logsFull = [IO.Path]::GetFullPath($logsRoot).TrimEnd('\') + '\'
    $oldRunLogs = @(Get-ChildItem -LiteralPath $logsRoot -Directory -Force | Where-Object {
        $_.Name -match '^[0-9a-f]{32}$' -and -not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint)
    })
    foreach($old in @($oldRunLogs | Where-Object { $_.LastWriteTimeUtc -lt [DateTime]::UtcNow.AddDays(-14) })) {
        if(([IO.Path]::GetFullPath($old.FullName)).StartsWith($logsFull,[StringComparison]::OrdinalIgnoreCase)) { Remove-Item -LiteralPath $old.FullName -Recurse -Force }
    }
    $retained = @($oldRunLogs | Where-Object { Test-Path -LiteralPath $_.FullName } | Sort-Object LastWriteTimeUtc -Descending)
    foreach($old in @($retained | Select-Object -Skip 9)) {
        if(([IO.Path]::GetFullPath($old.FullName)).StartsWith($logsFull,[StringComparison]::OrdinalIgnoreCase)) { Remove-Item -LiteralPath $old.FullName -Recurse -Force }
    }
    $logDir = Join-Path $logsRoot $runId
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null
    $state = [ordered]@{ status='Starting'; runId=$runId; databaseName=$DatabaseName; releaseSha=$ReleaseSha; releaseMode='B'; backend=$null; proxy=$null; logDirectory=$logDir; startedAtUtc=[DateTimeOffset]::UtcNow }
    Write-RuntimeState $state
    $connection = "Server=$sqlServer;Database=$DatabaseName;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
    $envVars = @{
      DOTNET_ROOT=$tools; PATH="$tools;$env:PATH"; ASPNETCORE_ENVIRONMENT='Production'; ASPNETCORE_URLS="http://127.0.0.1:$backendPort";
      Cors__AllowedOrigins__0=$(if ($TrustCloudflareClientIp) { $PublicOrigin.TrimEnd('/') } else { "http://127.0.0.1:$proxyPort" }); ConnectionStrings__DefaultConnection=$connection; JwtSettings__SecretKey=$jwtSecret;
      Authentication__RegistrationEnabled='false';
      Mqtt__Enabled='false'; Mqtt__CommandDispatchEnabled='false'; Mqtt__AcknowledgementTopicFilter=''; Mqtt__TelemetryTopicFilter='';
      CommandQueue__CommandCreationEnabled='false'; ManualIrrigation__Enabled='false'; AutomaticIrrigation__EvaluationEnabled='false'; AutomaticIrrigation__DryRun='true';
      PlantDoctor__Release__EnableImageAssessment='false'; PlantDoctor__Release__EnableChat='false'; DemoRetention__Enabled='true';
      DemoRetention__InitialDelayMinutes='5'; DemoRetention__IntervalMinutes='360'; DemoRetention__BatchSize='250';
      DemoRetention__SensorReadingsDays='30'; DemoRetention__AlertsDays='90'; DemoRetention__RefreshTokensDays='7';
      DemoRetention__SystemLogsDays='14'; DemoRetention__IrrigationHistoryDays='90'; DemoRetention__PlantDoctorHistoryDays='30';
      BoundedFileLogging__Enabled='true'; BoundedFileLogging__Path=(Join-Path $logDir 'backend.log');
      CameraMonitoring__Enabled='false'; CameraMonitoring__EnableTestProvider='false'; CameraMonitoring__SnapshotStoragePath=(Join-Path $dataRoot 'snapshots'); CameraMonitoring__MaxImageBytes='5242880'; CameraMonitoring__MaxStorageBytes='536870912';
      Logging__LogLevel__Default='Warning'; Logging__LogLevel__Microsoft='Warning'
    }
    $prior=@{}; foreach($key in $envVars.Keys){$prior[$key]=[Environment]::GetEnvironmentVariable($key,'Process');[Environment]::SetEnvironmentVariable($key,[string]$envVars[$key],'Process')}
    try {
      $backend=Start-Process -FilePath $dotnet -ArgumentList ('"'+$apiDll+'"') -WorkingDirectory $releaseRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $logDir 'api.stdout.log') -RedirectStandardError (Join-Path $logDir 'api.stderr.log')
      $state.backend=Get-StartedIdentity $backend $dotnet $apiDll
      Write-RuntimeState $state
      if ([string]::IsNullOrWhiteSpace([string]$state.backend.commandLine)) { throw 'Backend process identity could not be recorded; runtime state is retained for manual inspection.' }
      $state.status='BackendStarting'; Write-RuntimeState $state
      $ready=$false
      for($i=0;$i -lt 45;$i++){Start-Sleep -Seconds 1;try{$h=Invoke-RestMethod -Uri "http://127.0.0.1:$backendPort/health/ready" -TimeoutSec 2;if($h.databaseName -ne $DatabaseName -or $h.database -ne 'Ready' -or $h.commandCreationEnabled -ne $false -or $h.commandDispatchEnabled -ne $false -or $h.acknowledgementSubscriptionEnabled -ne $false -or $h.mqttBroker -ne 'Disabled' -or $h.registrationEnabled -ne $false -or $h.plantDoctorImageAssessmentEnabled -ne $false -or $h.plantDoctorChatEnabled -ne $false){throw 'Readiness identity, Release B, registration or control guard mismatch.'};$ready=$true;break}catch{if($backend.HasExited){break}}}
      if(-not $ready){throw 'Backend readiness failed; state retained for identity-based recovery.'}
      $proxyEnv=@{PHASE8_PROXY_HOST='127.0.0.1';PHASE8_PROXY_PORT=[string]$proxyPort;PHASE8_BACKEND_PORT=[string]$backendPort;PHASE8_FRONTEND_DIST=$frontendDist;PHASE9_TRUST_CLOUDFLARE_CLIENT_IP=([string][bool]$TrustCloudflareClientIp).ToLowerInvariant();PHASE10_PUBLIC_ORIGIN=$(if ($TrustCloudflareClientIp) {$PublicOrigin.TrimEnd('/')} else {"http://127.0.0.1:$proxyPort"})}
      foreach($key in $proxyEnv.Keys){$prior[$key]=[Environment]::GetEnvironmentVariable($key,'Process');[Environment]::SetEnvironmentVariable($key,[string]$proxyEnv[$key],'Process')}
      $proxy=Start-Process -FilePath $node -ArgumentList ('"'+$proxyScript+'"') -WorkingDirectory $releaseRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $logDir 'proxy.stdout.log') -RedirectStandardError (Join-Path $logDir 'proxy.stderr.log')
      $state.proxy=Get-StartedIdentity $proxy $node $proxyScript
      Write-RuntimeState $state
      if ([string]::IsNullOrWhiteSpace([string]$state.proxy.commandLine)) { throw 'Proxy process identity could not be recorded; runtime state is retained for manual inspection.' }
      $homeResponse=Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$proxyPort/" -TimeoutSec 8
      if($homeResponse.StatusCode -ne 200){throw 'Frontend proxy smoke failed.'}
      $state.status='Ready';Write-RuntimeState $state
    } finally { foreach($key in $prior.Keys){[Environment]::SetEnvironmentVariable($key,$prior[$key],'Process')} ; $jwtSecret=$null; $connection=$null }
} catch {
    $cleanupResults=@()
    foreach($entry in @($state.proxy,$state.backend)) { if($null -ne $entry){try{$cleanupResults += Stop-RecordedProcess $entry 'startup failure'}catch{$cleanupResults += "Identity mismatch, process preserved: $($_.Exception.Message)"}} }
    $state.status='StartupFailed'
    $state.cleanup=$cleanupResults
    try { Write-RuntimeState $state } catch { }
    throw
} finally { if($lock){$lock.Dispose()}; Remove-Item -LiteralPath $lockFile -Force -ErrorAction SilentlyContinue }
Write-Output "PHASE9_LOCAL_RELEASE_READY mode=B db=$DatabaseName url=http://127.0.0.1:$proxyPort telemetryOnly=true commands=false aiImage=false aiChat=false"
