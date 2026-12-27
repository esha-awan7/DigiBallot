# =====================================================================================
# DigiBallot - start the website on https://localhost:7180
#
#     powershell -ExecutionPolicy Bypass -File .\run.ps1
#
# Run setup.ps1 once before the first start. Press Ctrl+C to stop the site.
# OTP codes are printed in this window when Gmail (Smtp:Host) is not configured.
# =====================================================================================

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if (-not (Test-Path 'frontend\wwwroot\lib\bootstrap')) {
    Write-Host 'Front-end libraries are missing; downloading them first...' -ForegroundColor Yellow
    & (Join-Path $PSScriptRoot 'tools\get-libs.ps1')
}

dotnet run --project 'backend\DigiBallot.Web' --launch-profile https
