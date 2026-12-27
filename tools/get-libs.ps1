# =====================================================================================
# DigiBallot - downloads the front-end libraries into frontend\wwwroot\lib
#
# Run once from the repository root (PowerShell):
#     powershell -ExecutionPolicy Bypass -File tools\get-libs.ps1
#
# Libraries (pinned versions, served from the jsDelivr CDN):
#   Bootstrap 5.3.3, Bootstrap Icons 1.11.3, jQuery 3.7.1, jQuery Validation 1.19.5,
#   jQuery Validation Unobtrusive 4.0.0, Chart.js 4.4.1
# The downloaded files are committed with the project, so the site works offline afterwards.
# =====================================================================================

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$repoRoot = Split-Path -Parent $PSScriptRoot
$lib = Join-Path $repoRoot 'frontend\wwwroot\lib'

$files = @(
    @{ Url = 'https://cdn.jsdelivr.net/npm/bootstrap@5.3.3/dist/css/bootstrap.min.css';                          Path = 'bootstrap\dist\css\bootstrap.min.css' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/bootstrap@5.3.3/dist/js/bootstrap.bundle.min.js';                     Path = 'bootstrap\dist\js\bootstrap.bundle.min.js' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/bootstrap@5.3.3/LICENSE';                                             Path = 'bootstrap\LICENSE' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css';                 Path = 'bootstrap-icons\font\bootstrap-icons.min.css' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff2';             Path = 'bootstrap-icons\font\fonts\bootstrap-icons.woff2' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff';              Path = 'bootstrap-icons\font\fonts\bootstrap-icons.woff' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/LICENSE';                                      Path = 'bootstrap-icons\LICENSE' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/jquery@3.7.1/dist/jquery.min.js';                                     Path = 'jquery\dist\jquery.min.js' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/jquery@3.7.1/LICENSE.txt';                                            Path = 'jquery\LICENSE.txt' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/jquery-validation@1.19.5/dist/jquery.validate.min.js';                Path = 'jquery-validation\dist\jquery.validate.min.js' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/jquery-validation@1.19.5/LICENSE.md';                                 Path = 'jquery-validation\LICENSE.md' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/jquery-validation-unobtrusive@4.0.0/dist/jquery.validate.unobtrusive.min.js'; Path = 'jquery-validation-unobtrusive\dist\jquery.validate.unobtrusive.min.js' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/chart.js@4.4.1/dist/chart.umd.js';                                    Path = 'chart.js\chart.umd.js' },
    @{ Url = 'https://cdn.jsdelivr.net/npm/chart.js@4.4.1/LICENSE.md';                                           Path = 'chart.js\LICENSE.md' }
)

foreach ($file in $files) {
    $target = Join-Path $lib $file.Path
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Write-Host ("Downloading {0}" -f $file.Path)
    Invoke-WebRequest -Uri $file.Url -OutFile $target -UseBasicParsing
}

Write-Host ''
Write-Host "Done. Libraries are in $lib" -ForegroundColor Green
