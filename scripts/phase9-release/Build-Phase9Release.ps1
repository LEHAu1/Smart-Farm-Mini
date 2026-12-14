[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9a-f]{40}$')]
    [string]$CommitSha,
    [ValidateSet('B')]
    [string]$ReleaseMode = 'B'
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$dotnet = 'D:\Tools\SmartFarmDotNet10_1016\dotnet.exe'
$releaseRoot = Join-Path $env:LOCALAPPDATA "SmartFarmMini\Phase9\releases\$CommitSha"
$stagingRoot = Join-Path $env:LOCALAPPDATA ("SmartFarmMini\Phase9\staging\{0}.{1}" -f $CommitSha, [guid]::NewGuid().ToString('N'))

$head = (& git -C $repoRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $head -ne $CommitSha) { throw 'CommitSha must exactly match repository HEAD.' }
& git -C $repoRoot diff --quiet HEAD --
if ($LASTEXITCODE -ne 0) { throw 'Tracked source changes exist; commit/review them before creating an immutable release.' }
$untracked = @(& git -C $repoRoot status --porcelain=v1 -uall | Where-Object { $_.StartsWith('?? ') } | ForEach-Object { $_.Substring(3).Replace('\','/') })
$allowedUntracked = @('actuator_safety_core_tests.obj','command_protocol_tests.obj','firmware/esp32-camera/.vscode/c_cpp_properties.json','firmware/esp32-camera/.vscode/extensions.json','firmware/esp32-camera/.vscode/launch.json','firmware/esp32-controller/SmartFarmMini/SmartFarmMini.ino')
$unexpectedUntracked = @($untracked | Where-Object { $_ -notin $allowedUntracked })
if ($unexpectedUntracked.Count -gt 0) { throw 'Unexpected untracked files exist; move/review them before making a release artifact.' }
if (Test-Path -LiteralPath $releaseRoot) { throw 'Immutable release directory already exists; refusing overwrite.' }
if (-not (Test-Path -LiteralPath $dotnet)) { throw 'Pinned patched .NET SDK executable is missing.' }
$signature = Get-AuthenticodeSignature -LiteralPath $dotnet
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation') { throw 'Pinned .NET executable signature check failed.' }
if ((& $dotnet --version).Trim() -ne '10.0.405') { throw 'Pinned SDK must be 10.0.405.' }

$frontendRoot = Join-Path $repoRoot 'frontend\smartfarm-web'
$backendProject = Join-Path $repoRoot 'backend\SmartFarm.WebAPI\SmartFarm.WebAPI.csproj'
$previous = @{}
$keys = @('VITE_API_BASE_URL','VITE_E2E_MODE','VITE_CONTROL_DISABLED','VITE_DEMO_MODE','VITE_PLANT_DOCTOR_ENABLED','VITE_PUBLIC_REGISTRATION_ENABLED','VITE_GOOGLE_AUTH_ENABLED')
foreach ($key in $keys) { $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }
try {
    New-Item -ItemType Directory -Path (Join-Path $stagingRoot 'backend'),(Join-Path $stagingRoot 'frontend') -Force | Out-Null
    Push-Location $repoRoot
    try {
        & $dotnet publish $backendProject --configuration Release --output (Join-Path $stagingRoot 'backend')
        if ($LASTEXITCODE -ne 0) { throw 'Backend publish failed.' }
    } finally { Pop-Location }
    $env:VITE_API_BASE_URL = '/'
    $env:VITE_E2E_MODE = 'true'
    $env:VITE_CONTROL_DISABLED = 'true'
    $env:VITE_DEMO_MODE = 'true'
    $env:VITE_PLANT_DOCTOR_ENABLED = 'false'
    $env:VITE_PUBLIC_REGISTRATION_ENABLED = 'false'
    $env:VITE_GOOGLE_AUTH_ENABLED = 'false'
    Push-Location $frontendRoot
    try {
        & npm.cmd ci
        if ($LASTEXITCODE -ne 0) { throw 'Frontend npm ci failed.' }
        & npm.cmd run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend production build failed.' }
    } finally { Pop-Location }
    Get-ChildItem -LiteralPath (Join-Path $frontendRoot 'dist') -Force | Copy-Item -Destination (Join-Path $stagingRoot 'frontend') -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\phase8-local-demo\proxy.mjs') -Destination (Join-Path $stagingRoot 'proxy.mjs') -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\phase8-local-demo\proxy-limits.mjs') -Destination (Join-Path $stagingRoot 'proxy-limits.mjs') -Force
} catch {
    throw
} finally {
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process') }
}

$files = Get-ChildItem -LiteralPath $stagingRoot -File -Recurse | ForEach-Object {
    $relative = $_.FullName.Substring($stagingRoot.TrimEnd('\').Length + 1).Replace('\','/')
    [pscustomobject]@{ path = $relative; sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
}
$manifest = [pscustomobject]@{
    commitSha = $CommitSha
    releaseMode = $ReleaseMode
    builtAtUtc = [DateTimeOffset]::UtcNow
    effectiveConfigRequired = [ordered]@{
        Authentication_RegistrationEnabled = $false
        CameraMonitoring_Enabled = $false
        BoundedFileLogging_Enabled = $true
        DemoRetention_Enabled = $true
        VITE_DEMO_MODE = $true
        VITE_GOOGLE_AUTH_ENABLED = $false
        VITE_PLANT_DOCTOR_ENABLED = $false
        VITE_PUBLIC_REGISTRATION_ENABLED = $false
        PlantDoctor_EnableImageAssessment = $false
        PlantDoctor_EnableChat = $false
        CommandQueue_CommandCreationEnabled = $false
        Mqtt_CommandDispatchEnabled = $false
        Mqtt_AcknowledgementTopicFilter = ''
        Mqtt_Enabled = $false
        ManualIrrigation_Enabled = $false
        AutomaticIrrigation_EvaluationEnabled = $false
        AutomaticIrrigation_DryRun = $true
    }
    files = @($files)
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $stagingRoot 'release-manifest.json') -Encoding UTF8
New-Item -ItemType Directory -Path (Split-Path -Parent $releaseRoot) -Force | Out-Null
Move-Item -LiteralPath $stagingRoot -Destination $releaseRoot
Get-ChildItem -LiteralPath $releaseRoot -File -Recurse | ForEach-Object { $_.IsReadOnly = $true }
Write-Output "PHASE9_IMMUTABLE_RELEASE_READY commit=$CommitSha mode=$ReleaseMode path=$releaseRoot"
