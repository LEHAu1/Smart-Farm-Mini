[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$homeRoot=Join-Path $env:LOCALAPPDATA 'SmartFarmMini\Phase9'
$stateFile=Join-Path $homeRoot 'runtime.json'
if(!(Test-Path -LiteralPath $stateFile)){throw 'No Phase 9 state file exists; no process was stopped.'}
$state=Get-Content -Raw -LiteralPath $stateFile|ConvertFrom-Json
if($state.releaseMode -ne 'B' -or $state.databaseName -notmatch '^SmartFarmMini_Phase9_Demo_[0-9A-Fa-f]{8}$' -or $state.status -notin @('Starting','BackendStarting','Ready','StartupFailed')){throw 'Runtime state guard failed.'}
$ownedPids=@(@($state.backend,$state.proxy)|Where-Object {$null -ne $_ -and $null -ne $_.pid}|ForEach-Object {[int]$_.pid})
foreach($port in @(5290,5291)){
 $listeners=@(Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)
 foreach($listener in $listeners){if($listener.OwningProcess -notin $ownedPids){throw "Port $port has an unrecorded listener; preserving state and process."}}
}
if($state.status -eq 'Ready' -and ($null -eq $state.backend -or $null -eq $state.proxy)){throw 'Ready state is missing a process identity; preserving state.'}
$logsRoot=[IO.Path]::GetFullPath((Join-Path $homeRoot 'data\logs')).TrimEnd('\')+'\'
if([string]::IsNullOrWhiteSpace([string]$state.logDirectory) -or -not ([IO.Path]::GetFullPath([string]$state.logDirectory)).StartsWith($logsRoot,[StringComparison]::OrdinalIgnoreCase)){throw 'Log path is outside the Phase 9 data root.'}
function Get-MatchedProcess($entry){
 if($null -eq $entry -or $null -eq $entry.pid){return $null}
 $p=Get-CimInstance Win32_Process -Filter "ProcessId = $([int]$entry.pid)" -ErrorAction SilentlyContinue
 if($null -eq $p){return $null}
 $created=if($p.CreationDate -is [DateTime]){$p.CreationDate.ToUniversalTime()}else{[Management.ManagementDateTimeConverter]::ToDateTime([string]$p.CreationDate).ToUniversalTime()}
 $recorded=if($entry.createdUtc -is [DateTime]){$entry.createdUtc.ToUniversalTime()}else{[DateTimeOffset]::Parse([string]$entry.createdUtc).UtcDateTime}
 if($p.ExecutablePath -ne $entry.exe -or [Math]::Abs(($created-$recorded).TotalSeconds) -gt 2 -or $p.CommandLine -ne $entry.commandLine -or $p.CommandLine -notmatch [regex]::Escape($state.releaseSha) -or $p.CommandLine -notmatch [regex]::Escape([string]$entry.expectedArgument)){throw "PID $($entry.pid) no longer matches recorded process identity; refusing to stop it."}
 return Get-Process -Id ([int]$entry.pid) -ErrorAction Stop
}
$stopEvidence=Join-Path $state.logDirectory 'process-stop.log'
function Stop-VerifiedProcess($entry){
 $proc=Get-MatchedProcess $entry
 if($null -eq $proc){return "already-exited pid=$($entry.pid)"}
 $graceful=$false
 try{$graceful=[bool]$proc.CloseMainWindow()}catch{$graceful=$false}
 if($graceful -and $proc.WaitForExit(8000)){return "graceful-stop pid=$($entry.pid)"}
 # Hidden console processes have no window to receive CloseMainWindow. Force termination
 # is permitted only after PID, creation time, executable and full command line revalidate.
 $stillOwned=Get-MatchedProcess $entry
 if($null -eq $stillOwned){return "exited-during-grace-period pid=$($entry.pid)"}
 Stop-Process -Id $stillOwned.Id -Force -ErrorAction Stop
 if(Get-Process -Id $stillOwned.Id -ErrorAction SilentlyContinue){throw "Verified process $($stillOwned.Id) did not exit after termination."}
 return "graceful-unavailable-or-timeout;force-stopped-verified-owned-pid=$($entry.pid)"
}
foreach($entry in @($state.proxy,$state.backend)){
 if($null -eq $entry){continue}
 $result=Stop-VerifiedProcess $entry
 Add-Content -LiteralPath $stopEvidence -Value ("{0:o} {1}" -f [DateTimeOffset]::UtcNow,$result)
}
Remove-Item -LiteralPath $stateFile -Force
Write-Output "PHASE9_LOCAL_RELEASE_STOPPED runId=$($state.runId) db=$($state.databaseName)"
