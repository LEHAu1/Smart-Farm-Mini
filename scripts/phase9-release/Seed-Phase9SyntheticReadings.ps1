[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory)]
    [ValidateSet('SmartFarmMini_Phase9_Demo_6C12A4F9')]
    [string]$DatabaseName
)

$ErrorActionPreference = 'Stop'
$sqlServer = '(localdb)\MSSQLLocalDB'
$sqlFile = Join-Path $PSScriptRoot 'Seed-Phase9SyntheticReadings.sql'

function Assert-LocalDbInstanceIdentity([string]$SqlServerName) {
    if (-not (Get-Command sqllocaldb -ErrorAction SilentlyContinue)) { throw 'sqllocaldb is required.' }
    $infoLines = @(& sqllocaldb info MSSQLLocalDB)
    if ($LASTEXITCODE -ne 0) { throw 'Unable to inspect logical LocalDB instance.' }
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
        throw 'LocalDB logical instance, owner, state, or dynamic SQL pipe identity did not match.'
    }
}

if (-not (Test-Path -LiteralPath $sqlFile -PathType Leaf)) { throw 'Synthetic seed SQL is missing.' }
$master = @(& sqlcmd -S $sqlServer -E -d master -h -1 -W -Q "SET NOCOUNT ON; SELECT @@SERVERNAME; SELECT DB_NAME(); SELECT COUNT(*) FROM sys.databases WHERE name=N'$DatabaseName' AND state_desc=N'ONLINE';")
if ($LASTEXITCODE -ne 0 -or $master.Count -lt 3 -or $master[1].Trim() -ne 'master' -or $master[2].Trim() -ne '1') {
    throw 'Expected LocalDB master identity or exact online demo database was not verified.'
}
Assert-LocalDbInstanceIdentity $master[0].Trim()

if (-not $PSCmdlet.ShouldProcess("$sqlServer.$DatabaseName", 'Insert nine explicitly synthetic offline telemetry rows into the guarded demo fixture')) { return }
& sqlcmd -S $sqlServer -E -d $DatabaseName -b -v "ExpectedServerName=$($master[0].Trim())" -i $sqlFile
if ($LASTEXITCODE -ne 0) { throw 'Guarded synthetic seed failed; SQL transaction rolled back.' }
Write-Output "PHASE9_SYNTHETIC_FIXTURE_SEEDED db=$DatabaseName serverIdentityVerified=true mqtt=false commands=0 physicalTelemetry=false"
