#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidatePattern('^[A-Za-z0-9_]{1,80}$')][string]$LocalDbInstance = 'MSSQLLocalDB',
    [ValidatePattern('^[A-Za-z0-9_]{1,100}$')][string]$Database,
    [ValidateRange(1024, 65535)][int]$ApiPort = 7043,
    [ValidateRange(1024, 65535)][int]$WebPort = 5173,
    [switch]$Setup,
    [switch]$Local,
    [switch]$FullIntegration,
    [switch]$CheckOnly,
    [switch]$TestEmail,
    [string]$EmailRecipient,
    [ValidatePattern('^\S{1,400}$')][string]$VerifyEmailMessageId,
    [switch]$NoBrowser
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'Local-Configuration.ps1')
if ($Local -and $FullIntegration) { throw 'Choose either local development or Full Integration.' }
$configuredProviders = ($env:Ai__OpenAiApiKey -or $env:OPENAI_API_KEY) -and $env:Email__ApiKey -and $env:Email__Sender -and $env:Mapping__ApiKey
$enableFull = !$Local -and ($FullIntegration -or $env:Assessment__FullIntegration -eq 'true' -or $configuredProviders -or $TestEmail -or $VerifyEmailMessageId)
if (!$Database) { $Database = if ($enableFull) { 'Surakuma_Assessment_Full' } else { 'Surakuma_Development' } }
$developmentDatabase = $Database -in @('Surakuma', 'Surakuma_Development')
if ($FullIntegration -and $developmentDatabase) { throw 'Choose a dedicated assessment database name for Full Integration.' }
$legacyFile = Join-Path $repo "backend/data/assessment/$Database/ASSESSMENT-ACCESS-PRIVATE.md"
$assessment = $Database.StartsWith('Surakuma_Assessment_', [StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $legacyFile -PathType Leaf)
$fullIntegration = !$Local -and !$assessment -and !$developmentDatabase -and ($enableFull -or $Database -eq 'Surakuma_Assessment_Full')
$emailCommand = $TestEmail -or $VerifyEmailMessageId
if ($emailCommand -and (!$fullIntegration -or $Setup -or $CheckOnly -or ($TestEmail -and $VerifyEmailMessageId))) {
    throw 'Run -TestEmail or -VerifyEmailMessageId separately in Full Integration Mode after setup.'
}
if ([bool]$TestEmail -ne (![string]::IsNullOrWhiteSpace($EmailRecipient))) {
    throw 'Use -TestEmail with -EmailRecipient and an authorised real demonstration address.'
}
if (!$emailCommand) {
    if ($ApiPort -eq $WebPort) { throw 'Choose different API and web ports.' }
    $listeners = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
    foreach ($port in @($ApiPort, $WebPort)) {
        if ($port -in $listeners.Port) { throw "Port $port is already in use. Choose another port with -ApiPort or -WebPort." }
    }
}
$mode = if ($fullIntegration) { 'Full Integration' } elseif ($assessment) { 'Local assessment fixture' } else { 'Local development' }
Write-Host "====================================================`n SURAKUMA · $mode`n===================================================="

if ($Setup) {
    if ($assessment) { throw 'This private fixture already exists. Launch it without -Setup.' }
    & (Join-Path $PSScriptRoot 'Setup.ps1') -LocalDbInstance $LocalDbInstance -Database $Database -FullIntegration:$fullIntegration
}
$tools = Get-SurakumaTools
$apiSettings = Get-SurakumaEnvironment $LocalDbInstance $Database $assessment $fullIntegration
$api = Join-Path $repo 'backend/src/Surakuma.Api'
$frontend = Join-Path $repo 'frontend'
if (!$emailCommand -and !(Test-Path -LiteralPath (Join-Path $frontend 'node_modules/vite/bin/vite.js'))) {
    throw 'Frontend dependencies are missing. Run .\scripts\Start-Surakuma.ps1 -Setup first.'
}
if (!$Setup) {
    if (!$emailCommand) { Start-SurakumaLocalDb $tools $LocalDbInstance }
    & $tools.dotnet build $api --configuration Release --no-restore
    if ($LASTEXITCODE) { throw 'API build failed. Run .\scripts\Start-Surakuma.ps1 -Setup to restore dependencies.' }
    Write-Host '[PASS] Backend build and dependencies'
}

$apiUrl = "https://localhost:$ApiPort"
$webUrl = "http://localhost:$WebPort"
$apiSettings.ASPNETCORE_URLS = $apiUrl
$apiSettings.Cors__Origins__0 = $webUrl
$apiSettings.Cors__Origins__1 = "http://127.0.0.1:$WebPort"
if (($assessment -or $fullIntegration) -and !$env:Email__PortalBaseUrl) { $apiSettings.Email__PortalBaseUrl = $webUrl }
if ($TestEmail) {
    $apiSettings.Assessment__EmailTestRecipient = $EmailRecipient
    if ((Invoke-SurakumaApiCommand $tools $api $apiSettings '--test-assessment-email') -ne 0) {
        throw 'The authorised Brevo test did not receive an acceptance response.'
    }
    return
}
if ($VerifyEmailMessageId) {
    $apiSettings.Assessment__DeliveryMessageId = $VerifyEmailMessageId
    $verification = Invoke-SurakumaApiCommand $tools $api $apiSettings '--verify-assessment-email'
    exit $verification
}
$integrationReady = $true
if ($fullIntegration) {
    $healthExit = Invoke-SurakumaApiCommand $tools $api $apiSettings '--check-full-integration'
    if ($healthExit -notin @(0, 2)) { throw 'Assessment database verification failed. Check the output above.' }
    $integrationReady = $healthExit -eq 0
}
$webSettings = @{ SURAKUMA_API_PROXY = $apiUrl; VITE_API_URL = '/api/v1' }
foreach ($name in [Environment]::GetEnvironmentVariables('Process').Keys) {
    if ($name -match '^(Assessment__|Ai__|Email__|Mapping__|BrowserPush__|Jwt__|Seed__|ConnectionStrings__|OPENAI_API_KEY$)') {
        $webSettings[$name] = $null
    }
}
$logs = Join-Path $repo "tmp/startup/$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $logs | Out-Null
$apiProcess = $null
$webProcess = $null

function Wait-SurakumaReady([Diagnostics.Process]$Process, [string]$Url, [string]$ExpectedStatus) {
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        if ($Process.HasExited) { throw "$Url exited before it was ready. See $logs." }
        try {
            $response = Invoke-WebRequest -Uri $Url -SkipCertificateCheck -TimeoutSec 3
            if ($response.StatusCode -eq 200 -and
                (!$ExpectedStatus -or ($response.Content | ConvertFrom-Json).status -eq $ExpectedStatus)) { return }
        } catch { }
        Start-Sleep -Milliseconds 500
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "$Url did not become ready. Check the selected database and logs in $logs."
}

try {
    $dll = Join-Path $api 'bin/Release/net10.0/Surakuma.Api.dll'
    $apiProcess = Start-Process -FilePath $tools.dotnet -ArgumentList "`"$dll`"" -WorkingDirectory $api -Environment $apiSettings -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $logs 'api.log') -RedirectStandardError (Join-Path $logs 'api-error.log')
    Wait-SurakumaReady $apiProcess "$apiUrl/api/v1/ready" 'ready'
    Write-Host '[PASS] Backend API'
    $webProcess = Start-Process -FilePath $tools.node -ArgumentList @('node_modules/vite/bin/vite.js', '--host', 'localhost', '--port', $WebPort, '--strictPort') -WorkingDirectory $frontend -Environment $webSettings -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $logs 'web.log') -RedirectStandardError (Join-Path $logs 'web-error.log')
    Wait-SurakumaReady $webProcess $webUrl ''
    Wait-SurakumaReady $webProcess "$webUrl/api/v1/ready" 'ready'
    Write-Host '[PASS] Frontend application and API proxy'

    if ($integrationReady) { Write-Host "Surakuma is ready in $mode on database $Database." }
    else { Write-Host "[WARNING] Website is ready on $Database. Full Integration Mode is incomplete. See the checks above." }
    Write-Host "Website: $webUrl"
    Write-Host "Swagger: $apiUrl/swagger"
    Write-Host "API readiness: $apiUrl/api/v1/ready"
    Write-Host "Logs: $logs"
    if ($fullIntegration) { Write-Host 'See README.md for assessment sign-ins.' }
    if (!$CheckOnly) {
        if (!$NoBrowser) {
            try { Start-Process -FilePath $webUrl }
            catch { Write-Host "[WARNING] Browser could not open automatically. Open $webUrl." }
        }
        Write-Host 'Press Ctrl+C in this terminal to stop both services.'
        while (!$apiProcess.HasExited -and !$webProcess.HasExited) { Start-Sleep -Seconds 1 }
        throw "A Surakuma service exited. See $logs."
    }
    if (!$integrationReady) { exit 2 }
} finally {
    foreach ($process in @($webProcess, $apiProcess)) {
        if ($process -and !$process.HasExited) { $process.Kill($true); $process.WaitForExit() }
    }
}
