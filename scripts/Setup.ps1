#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidatePattern('^[A-Za-z0-9_]{1,80}$')][string]$LocalDbInstance = 'MSSQLLocalDB',
    [ValidatePattern('^[A-Za-z0-9_]{1,100}$')][string]$Database,
    [switch]$Assessment,
    [switch]$FullIntegration
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'Local-Configuration.ps1')

if (!$Database) {
    $Database = if ($FullIntegration) { 'Surakuma_Assessment_Full' }
        elseif ($Assessment) { "Surakuma_Assessment_$([Guid]::NewGuid().ToString('N'))" } else { 'Surakuma_Development' }
}
if ($Assessment -and $FullIntegration) { throw 'Choose Full Integration or the legacy private assessment fixture.' }
if (!$FullIntegration -and $Assessment.IsPresent -ne $Database.StartsWith('Surakuma_Assessment_', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use -Assessment with a fresh Surakuma_Assessment_ database name, or omit -Database for an automatically generated name.'
}
$tools = Get-SurakumaTools
$settings = Get-SurakumaEnvironment $LocalDbInstance $Database $Assessment $FullIntegration
$mode = if ($FullIntegration) { '--setup-full-integration' } else { '--setup' }
if ($Assessment) {
    $mode = '--seed-assessment'
    $settings.Seed__Password = 'Sk!' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16)) + 'a9'
}

$setupDirectory = Join-Path $repo 'tmp/startup'
$null = New-Item -ItemType Directory -Path $setupDirectory -Force
try { $setupLock = [IO.File]::Open((Join-Path $setupDirectory 'setup.lock'), 'OpenOrCreate', 'ReadWrite', 'None') }
catch [IO.IOException] { throw 'Setup is already running in this checkout. Wait for it to finish before retrying.' }
Push-Location -LiteralPath $repo
try {
    & $tools.dotnet tool restore
    if ($LASTEXITCODE) { throw '.NET tool restore failed. Check access to the NuGet package feed.' }
    & $tools.dotnet restore backend/Surakuma.sln
    if ($LASTEXITCODE) { throw '.NET dependency restore failed.' }
    Write-Host '[PASS] Backend dependencies'
    Push-Location -LiteralPath (Join-Path $repo 'frontend')
    try {
        & $tools['npm.cmd'] ci
        if ($LASTEXITCODE) { throw 'Frontend dependency installation failed. Check access to the npm registry.' }
        Write-Host '[PASS] Frontend dependencies'
    } finally { Pop-Location }

    & $tools.dotnet dev-certs https --check --quiet
    if ($LASTEXITCODE) {
        & $tools.dotnet dev-certs https
        if ($LASTEXITCODE) { throw 'Could not create the .NET HTTPS development certificate.' }
    }
    Start-SurakumaLocalDb $tools $LocalDbInstance

    $api = Join-Path $repo 'backend/src/Surakuma.Api'
    & $tools.dotnet build $api --configuration Release --no-restore
    if ($LASTEXITCODE) { throw 'Backend build failed. See the API output above.' }
    Write-Host "Preparing database $Database on $LocalDbInstance."
    if ((Invoke-SurakumaApiCommand $tools $api $settings $mode) -ne 0) { throw 'Database setup failed. See the API output above.' }
    $launchMode = if ($FullIntegration) { ' -FullIntegration' } elseif (!$Assessment) { ' -Local' } else { '' }
    Write-Host "Setup completed. Start with .\scripts\Start-Surakuma.ps1$launchMode -LocalDbInstance $LocalDbInstance -Database $Database"
    if ($Assessment) {
        Write-Host "Private assessment logins are in backend/data/assessment/$Database/ASSESSMENT-ACCESS-PRIVATE.md."
    }
} finally { Pop-Location; $setupLock.Dispose() }
