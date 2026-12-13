[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$frontendRoot = Join-Path $repoRoot 'frontend\smartfarm-web'
$keys = @('VITE_API_BASE_URL', 'VITE_E2E_MODE', 'VITE_CONTROL_DISABLED')
$previous = @{}
$previous['VITE_API_BASE_URL'] = [Environment]::GetEnvironmentVariable('VITE_API_BASE_URL', 'Process')
$previous['VITE_E2E_MODE'] = [Environment]::GetEnvironmentVariable('VITE_E2E_MODE', 'Process')
$previous['VITE_CONTROL_DISABLED'] = [Environment]::GetEnvironmentVariable('VITE_CONTROL_DISABLED', 'Process')
$exitCode = 1

try {
    $env:VITE_API_BASE_URL = '/'
    $env:VITE_E2E_MODE = 'true'
    $env:VITE_CONTROL_DISABLED = 'true'

    Push-Location $frontendRoot
    try {
        & npm.cmd run build
        $exitCode = $LASTEXITCODE
    } finally {
        Pop-Location
    }
} finally {
    foreach ($key in $keys) {
        # Environment changes are process-local and never written to .env.local.
        [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process')
    }
}

if ($exitCode -ne 0) { throw "Frontend build failed with exit code $exitCode." }

$indexPath = Join-Path $frontendRoot 'dist\index.html'
if (-not (Test-Path -LiteralPath $indexPath)) { throw 'Frontend build did not produce dist/index.html.' }
$entryMatch = [regex]::Match((Get-Content -Raw -LiteralPath $indexPath), 'src="/assets/(index-[^"]+\.js)"')
if (-not $entryMatch.Success) { throw 'Could not identify the production JavaScript entry point.' }
$bundlePath = Join-Path $frontendRoot ('dist\assets\' + $entryMatch.Groups[1].Value)
$bundle = Get-Content -Raw -LiteralPath $bundlePath
if (-not $bundle.Contains('configuredBaseUrl:`/`') -or -not $bundle.Contains('requireConfiguredBaseUrl:!0')) {
    throw 'Production bundle does not require explicit same-origin E2E API configuration.'
}

Write-Output 'PHASE8_FRONTEND_BUILD_PASS apiBase=same-origin e2eMode=true controlDisabled=true envFileModified=false'
