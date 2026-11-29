function Get-SurakumaTools {
    if (!$IsWindows) { throw 'SQL Server LocalDB requires Windows. See the prerequisites in README.md.' }
    $commands = @{}
    foreach ($name in @('git', 'dotnet', 'node', 'npm.cmd', 'sqllocaldb')) {
        $command = Get-Command $name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if (!$command) { throw "Missing $name. Install the Windows prerequisites listed in README.md and reopen PowerShell." }
        $commands[$name] = $command.Source
    }
    $sdk = & $commands.dotnet --version
    if ($LASTEXITCODE -or $sdk -notmatch '^10\.') {
        throw 'Install the .NET 10 SDK before continuing.'
    }
    Write-Host "[PASS] .NET SDK $sdk"
    $nodeVersion = & $commands.node --version
    if ($LASTEXITCODE -or ([version]$nodeVersion.TrimStart('v')).Major -lt 24) {
        throw 'Install Node.js 24 LTS before continuing.'
    }
    $npmVersion = & $commands['npm.cmd'] --version
    if ($LASTEXITCODE -or $npmVersion -notmatch '^\d+\.') { throw 'npm is unavailable. Repair the Node.js installation.' }
    Write-Host "[PASS] Node.js $nodeVersion and npm $npmVersion"
    return $commands
}

function Start-SurakumaLocalDb($Tools, [string]$Instance) {
    $instances = & $Tools.sqllocaldb info
    if ($LASTEXITCODE) { throw 'LocalDB could not list instances. Run PowerShell as the Windows account that owns the LocalDB instance.' }
    if ($Instance -notin @($instances | ForEach-Object { $_.Trim() })) {
        & $Tools.sqllocaldb create $Instance
        if ($LASTEXITCODE) { throw "Could not create LocalDB instance $Instance." }
    }
    & $Tools.sqllocaldb start $Instance
    if ($LASTEXITCODE) { throw "Could not start LocalDB instance $Instance." }
    Write-Host "[PASS] SQL Server LocalDB instance $Instance"
}

function Get-SurakumaEnvironment([string]$Instance, [string]$Database, [bool]$Assessment, [bool]$FullIntegration) {
    $settings = @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        DOTNET_ENVIRONMENT = 'Development'
        Assessment__FullIntegration = 'false'
        ConnectionStrings__Default = "Server=(localdb)\$Instance;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=10"
    }
    if ($FullIntegration) {
        $data = Join-Path (Split-Path -Parent $PSScriptRoot) "backend/data/full-integration/$Instance/$Database"
        $settings.Assessment__FullIntegration = 'true'
        $settings.Storage__DevelopmentDataPath = $data
        $settings.Storage__EvidencePath = Join-Path $data 'evidence'
    } elseif ($Assessment) {
        $data = Join-Path (Split-Path -Parent $PSScriptRoot) "backend/data/assessment/$Database"
        $settings.Storage__DevelopmentDataPath = $data
        $settings.Storage__EvidencePath = Join-Path $data 'evidence'
        $settings.Email__Provider = 'Capture'
        $settings.Ai__OpenAiApiKey = ''
        $settings.OPENAI_API_KEY = ''
        $settings.Ai__Tasks__triage__Provider = 'Rules'
        $settings.Ai__Tasks__embedding__Provider = 'Rules'
        $settings.Mapping__ApiKey = ''
        $settings.BrowserPush__PrivateKey = ''
        $settings.Jwt__Key = $null
    } else {
        $envFile = Join-Path (Split-Path -Parent $PSScriptRoot) '.env'
        if (!$env:Mapping__ApiKey -and (Test-Path -LiteralPath $envFile -PathType Leaf)) {
            $entry = Select-String -LiteralPath $envFile -Pattern '^\s*Mapping__ApiKey\s*=\s*(.*?)\s*$' | Select-Object -Last 1
            if ($entry) { $settings.Mapping__ApiKey = $entry.Matches[0].Groups[1].Value.Trim([char[]]@('"', "'")) }
        }
    }
    return $settings
}

function Invoke-SurakumaApiCommand($Tools, [string]$ApiDirectory, [hashtable]$Settings, [string]$Command) {
    $start = [Diagnostics.ProcessStartInfo]::new($Tools.dotnet)
    $start.WorkingDirectory = $ApiDirectory
    $start.ArgumentList.Add((Join-Path $ApiDirectory 'bin/Release/net10.0/Surakuma.Api.dll'))
    $start.ArgumentList.Add($Command)
    foreach ($name in $Settings.Keys) {
        if ($null -eq $Settings[$name]) { $null = $start.Environment.Remove($name) }
        else { $start.Environment[$name] = $Settings[$name] }
    }
    $start.UseShellExecute = $false
    $process = [Diagnostics.Process]::Start($start)
    try {
        while (!$process.WaitForExit(250)) { }
        return $process.ExitCode
    } finally {
        if (!$process.HasExited) { $process.Kill($true); $process.WaitForExit() }
        $process.Dispose()
    }
}
