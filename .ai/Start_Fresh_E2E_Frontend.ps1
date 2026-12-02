$ErrorActionPreference = 'Stop'

# Starts the frontend only after the dedicated E2E API proves its database and
# command-dispatch safety state. Values are process-scoped; no .env.local file
# is read from or modified here.
$repoRoot = Split-Path -Parent $PSScriptRoot
$frontendRoot = Join-Path $repoRoot 'frontend\smartfarm-web'
$expectedDatabase = 'SmartFarmMini_E2E_Fresh_20261126'
$expectedDeviceCode = 'FARM-ESP32-001'
$backendUrl = 'http://127.0.0.1:5206'
$expectedTelemetryTopic = "smartfarm/device/$expectedDeviceCode/telemetry"
$frontendPort = 5173

if (-not (Test-Path -LiteralPath (Join-Path $frontendRoot 'package.json'))) {
    throw 'Frontend package.json was not found.'
}

try {
    $health = Invoke-RestMethod -Method Get -Uri "$backendUrl/health/ready" -TimeoutSec 5
}
catch {
    throw 'Fresh E2E Backend health check failed on 127.0.0.1:5206; frontend was not started.'
}

if ($health.status -ne 'Ready' -or
    $health.database -ne 'Ready' -or
    $health.databaseName -cne $expectedDatabase -or
    $health.mqttBroker -ne 'Connected' -or
    $health.telemetryReady -ne $true -or
    $health.deviceRegisteredAndActive -ne $true -or
    $health.telemetryTopicFilter -cne $expectedTelemetryTopic -or
    $health.acknowledgementSubscriptionEnabled -ne $false -or
    $health.commandDispatchEnabled -ne $false -or
    $health.commandCreationEnabled -ne $false) {
    throw 'Backend preflight did not confirm the exact Fresh E2E database, telemetry readiness for FARM-ESP32-001, and command creation/dispatch disabled; frontend was not started.'
}

$portOwner = Get-NetTCPConnection -State Listen -LocalPort $frontendPort -ErrorAction SilentlyContinue
if ($portOwner) {
    throw 'Port 5173 is already in use. Stop the existing frontend and rerun this script so its API target is unambiguous.'
}

$oldApiBase = [Environment]::GetEnvironmentVariable('VITE_API_BASE_URL', 'Process')
$oldControlDisabled = [Environment]::GetEnvironmentVariable('VITE_CONTROL_DISABLED', 'Process')
$oldE2eMode = [Environment]::GetEnvironmentVariable('VITE_E2E_MODE', 'Process')
try {
    $env:VITE_API_BASE_URL = "$backendUrl"
    $env:VITE_CONTROL_DISABLED = 'true'
    $env:VITE_E2E_MODE = 'true'
    Write-Output "Preflight=PASS; database=$expectedDatabase; device=$expectedDeviceCode; telemetryReady=true; commandCreationEnabled=false; commandDispatchEnabled=false."
    Write-Output "Frontend API target=$backendUrl; controls disabled; .env.local unchanged."
    Set-Location -LiteralPath $frontendRoot
    # package.json already supplies --host 127.0.0.1 and vite.config.ts sets
    # strictPort=true. Do not forward duplicate flags through npm: PowerShell 5.1
    # plus npm can turn the extra host value into Vite's positional root path.
    & npm run dev
    if ($LASTEXITCODE -ne 0) {
        throw 'Vite exited with an error.'
    }
}
finally {
    [Environment]::SetEnvironmentVariable('VITE_API_BASE_URL', $oldApiBase, 'Process')
    [Environment]::SetEnvironmentVariable('VITE_CONTROL_DISABLED', $oldControlDisabled, 'Process')
    [Environment]::SetEnvironmentVariable('VITE_E2E_MODE', $oldE2eMode, 'Process')
}
