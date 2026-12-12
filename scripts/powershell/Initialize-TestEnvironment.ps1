[CmdletBinding()]
param(
    [string]$PythonEnvironmentPath = ".venv"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

function Resolve-Application {
    param(
        [Parameter(Mandatory)]
        [string[]]$Candidates
    )

    foreach ($candidate in $Candidates) {
        $command = Get-Command `
            -Name $candidate `
            -CommandType Application `
            -ErrorAction SilentlyContinue |
            Select-Object -First 1

        if ($null -ne $command) {
            return $command
        }
    }

    return $null
}

function Invoke-NativeCommand {
    param(
        [Parameter(Mandatory)]
        [string]$FilePath,

        [Parameter()]
        [string[]]$Arguments = @()
    )

    Write-Host "`n> $FilePath $($Arguments -join ' ')"

    $output = @(& $FilePath @Arguments 2>&1)
    $exitCode = $LASTEXITCODE

    foreach ($line in $output) {
        Write-Host $line
    }

    if ($exitCode -ne 0) {
        throw "Command failed with exit code $exitCode : $FilePath"
    }

    return (
        $output |
        ForEach-Object { $_.ToString() }
    ) -join "`n"
}

Write-Host "=========================================="
Write-Host " Windows Test Environment Manager"
Write-Host " Environment Provisioning"
Write-Host "=========================================="

# Resolve Python
if ($IsWindows) {
    $pythonCommand = Resolve-Application @("python", "py")

    if ($null -eq $pythonCommand) {
        throw "Python or the Python Launcher was not found."
    }

    $pythonPrefix = if ($pythonCommand.Name -match '^py(\.exe)?$') {
        @("-3")
    }
    else {
        @()
    }
}
else {
    $pythonCommand = Resolve-Application @("python3", "python")

    if ($null -eq $pythonCommand) {
        throw "Python was not found."
    }

    $pythonPrefix = @()
}

# Resolve .NET
$dotnetCommand = Resolve-Application @("dotnet")

if ($null -eq $dotnetCommand) {
    throw ".NET SDK was not found."
}

# Resolve environment and requirements paths
if ([System.IO.Path]::IsPathRooted($PythonEnvironmentPath)) {
    $venvPath = $PythonEnvironmentPath
}
else {
    $venvPath = Join-Path $repoRoot $PythonEnvironmentPath
}

$venvPath = [System.IO.Path]::GetFullPath($venvPath)

$requirementsPath = Join-Path $repoRoot "requirements-test.txt"
$solutionPath = Join-Path $repoRoot "WinTestEnvironmentManager.slnx"

if (-not (Test-Path $requirementsPath -PathType Leaf)) {
    throw "Missing requirements file: $requirementsPath"
}

if (-not (Test-Path $solutionPath -PathType Leaf)) {
    throw "Missing .NET solution: $solutionPath"
}

Write-Host "`n========== PYTHON ENVIRONMENT =========="

Write-Host "Python: $($pythonCommand.Source)"
Write-Host "Environment: $venvPath"

# Create or maintain the virtual environment.
# Re-running this command does not delete existing environments.
Invoke-NativeCommand `
    -FilePath $pythonCommand.Source `
    -Arguments (
        $pythonPrefix + @("-m", "venv", $venvPath)
    ) | Out-Null

if ($IsWindows) {
    $venvPython = Join-Path $venvPath "Scripts/python.exe"
}
else {
    $venvPython = Join-Path $venvPath "bin/python"
}

if (-not (Test-Path $venvPython -PathType Leaf)) {
    throw "Virtual environment Python executable was not created."
}

Write-Host "`n========== PYTHON DEPENDENCIES =========="

Invoke-NativeCommand `
    -FilePath $venvPython `
    -Arguments @(
        "-m",
        "pip",
        "install",
        "--disable-pip-version-check",
        "--no-input",
        "-r",
        $requirementsPath
    ) | Out-Null

$pythonVersion = Invoke-NativeCommand `
    -FilePath $venvPython `
    -Arguments @("--version")

$pytestVersion = Invoke-NativeCommand `
    -FilePath $venvPython `
    -Arguments @("-m", "pytest", "--version")

Write-Host "`n========== .NET ENVIRONMENT =========="

$dotnetVersion = Invoke-NativeCommand `
    -FilePath $dotnetCommand.Source `
    -Arguments @("--version")

Invoke-NativeCommand `
    -FilePath $dotnetCommand.Source `
    -Arguments @("restore", $solutionPath) | Out-Null

Write-Host "`n========== PROVISIONING MANIFEST =========="

$manifest = [PSCustomObject]@{
    SchemaVersion = 1
    ProvisionedAtUtc = [DateTimeOffset]::UtcNow.ToString("O")
    MachineName = [Environment]::MachineName
    OperatingSystem = [System.Runtime.InteropServices.RuntimeInformation]::OSDescription
    PythonEnvironment = $venvPath
    PythonExecutable = $venvPython
    PythonVersion = $pythonVersion.Trim()
    PytestVersion = $pytestVersion.Trim()
    DotNetSdkVersion = $dotnetVersion.Trim()
    RequirementsFile = "requirements-test.txt"
}

$artifactDirectory = Join-Path $repoRoot "artifacts"

New-Item `
    -ItemType Directory `
    -Path $artifactDirectory `
    -Force | Out-Null

$manifestPath = Join-Path $artifactDirectory "provisioning-manifest.json"

$json = $manifest | ConvertTo-Json -Depth 5

[System.IO.File]::WriteAllText(
    $manifestPath,
    $json,
    [System.Text.UTF8Encoding]::new($false)
)

Write-Host "Python: $pythonVersion"
Write-Host "pytest: $pytestVersion"
Write-Host ".NET SDK: $dotnetVersion"
Write-Host "Manifest: $manifestPath"

Write-Host "`n=========================================="
Write-Host "Environment provisioning completed."
Write-Host "=========================================="
