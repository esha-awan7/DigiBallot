# =====================================================================================
# DigiBallot - one-time setup on your Windows PC (local SQL Server only)
#
# Run from the repository folder in PowerShell:
#     powershell -ExecutionPolicy Bypass -File .\setup.ps1
#
# It will:
#   1. create the DigiBallot database with sample data      (database\DigiBallot.sql)
#   2. create the limited SQL login digiballot_app           (database\DigiBallot_AppLogin.sql)
#   3. store the connection string, OTP key and first admin  (.NET user-secrets, never in Git)
#   4. download Bootstrap, icons, jQuery validation, Chart.js (frontend\wwwroot\lib)
#   5. trust the local HTTPS certificate
#
# Before running: SQL Server must allow "SQL Server and Windows Authentication mode" (see README).
# Re-running is safe: it rebuilds the database from scratch (sample data again).
# =====================================================================================

param(
    [string]$Server,
    [switch]$SkipDatabase
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$project = 'backend\DigiBallot.Web'

function Read-Secret([string]$prompt) {
    $secure = Read-Host -Prompt $prompt -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

function Step([string]$text) { Write-Host ''; Write-Host "==> $text" -ForegroundColor Cyan }

# ---------------------------------------------------------------- Checks
Step 'Checking tools'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw '.NET SDK not found. Install the .NET 10 SDK from https://dotnet.microsoft.com/download' }
if (-not (dotnet --list-sdks | Select-String '^10\.')) { throw 'The .NET 10 SDK is required (dotnet --list-sdks shows no 10.x).' }
if (-not $SkipDatabase -and -not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw 'sqlcmd not found. Install "SQL Server command line utilities", or run the scripts in SSMS and use -SkipDatabase.'
}
Write-Host 'OK'

# ---------------------------------------------------------------- Inputs
Write-Host ''
Write-Host 'Your SQL Server instance: "localhost" for a default instance (Developer edition),' -ForegroundColor Gray
Write-Host 'or "localhost\SQLEXPRESS" for SQL Server Express. Check with: Get-Service MSSQL*' -ForegroundColor Gray
if (-not $Server) { $Server = Read-Host 'SQL Server name [localhost\SQLEXPRESS]' }
if ([string]::IsNullOrWhiteSpace($Server)) { $Server = 'localhost\SQLEXPRESS' }

$appPassword = Read-Secret 'Choose a password for the SQL login digiballot_app (8+ chars, upper, lower, digit, symbol; no quotes, spaces or $)'
$adminEmail = Read-Host 'First admin email [admin@digiballot.local]'
if ([string]::IsNullOrWhiteSpace($adminEmail)) { $adminEmail = 'admin@digiballot.local' }
$adminPassword = Read-Secret 'First admin password (8+ characters)'

# ---------------------------------------------------------------- Database
if (-not $SkipDatabase) {
    Step "Creating the DigiBallot database on $Server"
    sqlcmd -S $Server -E -C -b -i 'database\DigiBallot.sql'
    if ($LASTEXITCODE -ne 0) { throw 'DigiBallot.sql failed. Check the server name and that you are an administrator of SQL Server.' }

    Step 'Creating the limited login digiballot_app'
    sqlcmd -S $Server -E -C -b -i 'database\DigiBallot_AppLogin.sql' -v "AppPassword=$appPassword"
    if ($LASTEXITCODE -ne 0) { throw 'DigiBallot_AppLogin.sql failed. Is "SQL Server and Windows Authentication mode" enabled, and is the password complex enough?' }
}

# ---------------------------------------------------------------- Secrets
Step 'Saving secrets with dotnet user-secrets (stored outside the repository)'
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$hmacKey = [Convert]::ToBase64String($bytes)
$connection = "Server=$Server;Database=DigiBallot;User Id=digiballot_app;Password=$appPassword;TrustServerCertificate=True"

dotnet user-secrets set 'ConnectionStrings:DigiBallot' $connection --project $project | Out-Null
dotnet user-secrets set 'Otp:HmacKey' $hmacKey --project $project | Out-Null
dotnet user-secrets set 'Seed:AdminName' 'System Admin' --project $project | Out-Null
dotnet user-secrets set 'Seed:AdminEmail' $adminEmail --project $project | Out-Null
dotnet user-secrets set 'Seed:AdminPassword' $adminPassword --project $project | Out-Null
Write-Host 'OK (see them with: dotnet user-secrets list --project backend\DigiBallot.Web)'

# ---------------------------------------------------------------- Front-end libraries
Step 'Downloading front-end libraries'
& (Join-Path $PSScriptRoot 'tools\get-libs.ps1')

# ---------------------------------------------------------------- HTTPS certificate
Step 'Trusting the local HTTPS development certificate'
dotnet dev-certs https --trust

Write-Host ''
Write-Host 'Setup complete. Start the site with:  .\run.ps1' -ForegroundColor Green
Write-Host "Then log in at https://localhost:7180 with $adminEmail" -ForegroundColor Green
