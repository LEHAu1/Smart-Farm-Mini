#requires -Version 5.1
[CmdletBinding()]
param()

# Stops only PID/start-time/command-line identities recorded by Start_Phase7_Demo.ps1.
$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot
$LauncherPath = Join-Path $PSScriptRoot 'Start_Phase7_Demo.ps1'
$ManifestPath = Join-Path $env:LOCALAPPDATA 'SmartFarmMini\Phase7Demo\processes.json'
$ExpectedDatabase = 'SmartFarmPhase6Independent_228dfdcbfd154b248b97f559a561ad38'
$StoppedIds = New-Object System.Collections.ArrayList

if (-not (Test-Path -LiteralPath $ManifestPath)) {
    Write-Output 'No Phase 7 demo process manifest exists; no processes were stopped.'
    exit 0
}

$manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
if ($manifest.DatabaseName -cne $ExpectedDatabase) {
    throw 'The process manifest database guard does not match the approved demo clone; no process was stopped.'
}
if ($manifest.State -ne 'Running') {
    Write-Output 'The Phase 7 demo manifest is not marked Running; no process was stopped.'
    exit 0
}

function Test-RecordedProcess([object]$Worker, [object]$Record) {
    $proc = Get-CimInstance Win32_Process -Filter "ProcessId = $([int]$Record.Pid)" -ErrorAction SilentlyContinue
    if (-not $proc) { return $false }
    if ([string]$proc.Name -cne [string]$Record.Name -or [string]$proc.CommandLine -cne [string]$Record.CommandLine) { return $false }
    try {
        $actualStart = (Get-Process -Id ([int]$Record.Pid) -ErrorAction Stop).StartTime.ToUniversalTime()
        $recordedStart = [DateTime]::Parse([string]$Record.StartUtc).ToUniversalTime()
        if ([math]::Abs(($actualStart - $recordedStart).TotalSeconds) -gt 2) { return $false }
    }
    catch { return $false }

    $cmd = ([string]$proc.CommandLine).ToLowerInvariant()
    $name = ([string]$proc.Name).ToLowerInvariant()
    $scriptPath = $LauncherPath.ToLowerInvariant()
    if ([int]$Record.Pid -eq [int]$Worker.Pid) {
        if ($name -ne 'powershell.exe' -or -not $cmd.Contains($scriptPath)) { return $false }
        return $cmd.Contains(('-' + ([string]$Worker.ModeSwitch).ToLowerInvariant()))
    }

    if ([int]$Record.ParentPid -eq 0 -or [int]$Record.Depth -lt 1) { return $false }
    if ($Worker.Role -eq 'Backend') {
        return ($name -eq 'dotnet.exe' -and ($cmd.Contains('smartfarm.webapi.csproj') -or $cmd.Contains('smartfarm.webapi.dll')) -and $cmd.Contains($RepoRoot.ToLowerInvariant()))
    }
    if ($Worker.Role -eq 'Frontend' -or $Worker.Role -eq 'PlantDemo') {
        return ($name -eq 'node.exe' -and $cmd.Contains('node_modules\vite\bin\vite.js') -and $cmd.Contains($RepoRoot.ToLowerInvariant()))
    }
    return $false
}

$workers = @($manifest.Workers)
foreach ($worker in $workers) {
    $records = @($worker.ProcessRecords | Sort-Object -Property Depth -Descending)
    foreach ($record in $records) {
        if (-not (Test-RecordedProcess -Worker $worker -Record $record)) { continue }
        try {
            Stop-Process -Id ([int]$record.Pid) -Force -ErrorAction Stop
            [void]$StoppedIds.Add([int]$record.Pid)
        }
        catch { }
    }
}

$manifest.State = 'Stopped'
$manifest | Add-Member -MemberType NoteProperty -Name StoppedUtc -Value ([DateTime]::UtcNow.ToString('o')) -Force
$manifest | Add-Member -MemberType NoteProperty -Name StoppedProcessIds -Value @($StoppedIds.ToArray()) -Force
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $ManifestPath -Encoding UTF8

foreach ($port in @(5218, 5173, 5293)) {
    $remaining = @(Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)
    if ($remaining.Count -gt 0) {
        Write-Output "Port $port remains in use by a process not confirmed as owned by this demo launcher; it was left untouched."
    }
}
Write-Output "Phase 7 shutdown complete. Stopped $($StoppedIds.Count) recorded process(es); no unowned process was terminated."
