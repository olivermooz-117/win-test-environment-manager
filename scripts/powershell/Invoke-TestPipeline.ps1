[CmdletBinding()]
param(
    [string]$PythonEnvironmentPath = ".venv",

    [string]$SolutionPath = "WinTestEnvironmentManager.slnx",

    [string]$ResultsDirectory = "artifacts/test-results"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

function Resolve-ProjectPath {
    param([string]$Path)

    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }

    return [System.IO.Path]::GetFullPath(
        (Join-Path $repoRoot $Path)
    )
}

function Invoke-TestCommand {
    param(
        [string]$Name,
        [string]$FilePath,
        [string[]]$Arguments
    )

    Write-Host "`n=========================================="
    Write-Host "Running: $Name"
    Write-Host "=========================================="

    $started = [DateTimeOffset]::UtcNow

    try {
        $output = @(& $FilePath @Arguments 2>&1)
        $exitCode = $LASTEXITCODE

        if ($null -eq $exitCode) {
            $exitCode = 0
        }
    }
    catch {
        $output = @($_.Exception.Message)
        $exitCode = -1
    }

    foreach ($line in $output) {
        Write-Host $line
    }

    $completed = [DateTimeOffset]::UtcNow

    $status = if ($exitCode -eq 0) {
        "Passed"
    }
    else {
        "Failed"
    }

    $result = [PSCustomObject]@{
        Name = $Name
        Status = $status
        ExitCode = $exitCode
        StartedAtUtc = $started.ToString("O")
        CompletedAtUtc = $completed.ToString("O")
        DurationSeconds = (
            $completed - $started
        ).TotalSeconds
    }

    Write-Host "`nResult: $status"
    Write-Host "Exit code: $exitCode"

    return $result
}

$solution = Resolve-ProjectPath $SolutionPath
$resultsPath = Resolve-ProjectPath $ResultsDirectory
$venvPath = Resolve-ProjectPath $PythonEnvironmentPath

if (-not (Test-Path $solution -PathType Leaf)) {
    throw "Solution does not exist: $solution"
}

if (-not (Test-Path (Join-Path $repoRoot "tests/python") -PathType Container)) {
    throw "Python test directory does not exist."
}

if ($IsWindows) {
    $python = Join-Path $venvPath "Scripts/python.exe"
}
else {
    $python = Join-Path $venvPath "bin/python"
}

if (-not (Test-Path $python -PathType Leaf)) {
    throw "Virtual environment Python not found. Run Initialize-TestEnvironment.ps1 first."
}

$dotnetCommand = Get-Command `
    dotnet `
    -CommandType Application `
    -ErrorAction SilentlyContinue |
    Select-Object -First 1

if ($null -eq $dotnetCommand) {
    throw ".NET SDK was not found."
}

New-Item `
    -ItemType Directory `
    -Path $resultsPath `
    -Force | Out-Null

$startedAt = [DateTimeOffset]::UtcNow

Write-Host "=========================================="
Write-Host " Windows Test Environment Manager"
Write-Host " Automated Test Pipeline"
Write-Host "=========================================="

Write-Host "Solution: $solution"
Write-Host "Python: $python"
Write-Host "Results: $resultsPath"

# Execute the .NET test suite.
$dotnetResult = Invoke-TestCommand `
    -Name ".NET Unit Tests" `
    -FilePath $dotnetCommand.Source `
    -Arguments @(
        "test",
        $solution,
        "--logger",
        "trx;LogFileName=dotnet-tests.trx",
        "--results-directory",
        $resultsPath
    )

# Execute the Python test suite even if .NET tests fail.
$pythonReport = Join-Path $resultsPath "python-tests.xml"

$pythonResult = Invoke-TestCommand `
    -Name "Python Unit Tests" `
    -FilePath $python `
    -Arguments @(
        "-m",
        "pytest",
        "-q",
        (Join-Path $repoRoot "tests/python"),
        "--junitxml=$pythonReport"
    )

$completedAt = [DateTimeOffset]::UtcNow

$overallStatus = if (
    $dotnetResult.ExitCode -eq 0 -and
    $pythonResult.ExitCode -eq 0
) {
    "Passed"
}
else {
    "Failed"
}

$summary = [PSCustomObject]@{
    SchemaVersion = 1
    MachineName = [Environment]::MachineName
    OperatingSystem = [System.Runtime.InteropServices.RuntimeInformation]::OSDescription
    StartedAtUtc = $startedAt.ToString("O")
    CompletedAtUtc = $completedAt.ToString("O")
    OverallStatus = $overallStatus
    DotNetTests = $dotnetResult
    PythonTests = $pythonResult
    ResultsDirectory = $resultsPath
}

$summaryPath = Join-Path $repoRoot "artifacts/test-pipeline-summary.json"

$summaryJson = $summary | ConvertTo-Json -Depth 6

[System.IO.File]::WriteAllText(
    $summaryPath,
    $summaryJson,
    [System.Text.UTF8Encoding]::new($false)
)

Write-Host "`n=========================================="
Write-Host " TEST PIPELINE SUMMARY"
Write-Host "=========================================="

Write-Host ".NET: $($dotnetResult.Status)"
Write-Host "Python: $($pythonResult.Status)"
Write-Host "Overall: $overallStatus"
Write-Host "Summary: $summaryPath"

if ($overallStatus -eq "Failed") {
    exit 1
}

exit 0
