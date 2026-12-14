[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$stateFile = Join-Path (Join-Path $env:LOCALAPPDATA 'SmartFarmMini\Phase8LocalDemo') 'runtime.json'
if (-not (Test-Path -LiteralPath $stateFile)) { throw 'No Phase 8 runtime state exists; no process was stopped.' }
$state = Get-Content -Raw -LiteralPath $stateFile | ConvertFrom-Json
if ($state.DatabaseName -ne 'SmartFarmMini_Phase8_LocalDemo_20261212_A5EB08FF' -or
    $state.BackendPort -ne 5287 -or $state.ProxyPort -ne 5288 -or
    $state.BackendPath -notlike '*\backend\SmartFarm.WebAPI\bin\Release\net10.0\SmartFarm.WebAPI.dll' -or
    $state.ProxyPath -notlike '*\scripts\phase8-local-demo\proxy.mjs') {
    throw 'Runtime state does not match the guarded disposable Phase 8 acceptance processes.'
}

function Get-OwnedProcess([int]$processId, [string]$expectedPath, [string]$expectedExecutable) {
    $process = Get-CimInstance Win32_Process -Filter "ProcessId = $processId" -ErrorAction SilentlyContinue
    if ($null -eq $process) { return $null }
    if ($process.ExecutablePath -ne $expectedExecutable -or $process.CommandLine -notlike "*$expectedPath*") {
        throw "PID $processId no longer matches the Phase 8 owned-process identity; refusing to stop it."
    }
    return Get-Process -Id $processId -ErrorAction Stop
}

$api = Get-OwnedProcess -processId ([int]$state.BackendPid) -expectedPath $state.BackendPath -expectedExecutable $state.DotnetPath
$proxy = Get-OwnedProcess -processId ([int]$state.ProxyPid) -expectedPath $state.ProxyPath -expectedExecutable $state.NodePath
$forced = 0
foreach ($process in @($proxy, $api)) {
    if ($null -eq $process) { continue }
    try {
        if ($process.MainWindowHandle -ne 0) { [void]$process.CloseMainWindow() }
        if (-not $process.WaitForExit(5000)) {
            Stop-Process -Id $process.Id -Force -ErrorAction Stop
            $forced++
        }
    } catch {
        if (Get-Process -Id $process.Id -ErrorAction SilentlyContinue) {
            throw "Owned Phase 8 process $($process.Id) could not be stopped safely: $($_.Exception.Message)"
        }
    }
}

foreach ($processId in @([int]$state.BackendPid,[int]$state.ProxyPid)) {
    if (Get-Process -Id $processId -ErrorAction SilentlyContinue) { throw "Owned process $processId is still running; state file preserved." }
}
Remove-Item -LiteralPath $stateFile -Force
Write-Output "PHASE8_LOCAL_DEMO_STOPPED forcedProcessStops=$forced logs=$($state.LogDirectory)"
