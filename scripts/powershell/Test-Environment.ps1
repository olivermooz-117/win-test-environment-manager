[CmdletBinding()]
param(
    [string]$OutputPath = "artifacts/environment-manifest.json"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

if ([System.IO.Path]::IsPathRooted($OutputPath)) {
    $manifestPath = $OutputPath
}
else {
    $manifestPath = Join-Path $repoRoot $OutputPath
}

function Get-ToolResult {
    param(
        [Parameter(Mandatory)]
        [string]$Name,

        [Parameter(Mandatory)]
        [string[]]$Candidates,

        [Parameter(Mandatory)]
        [string[]]$Arguments,

        [Parameter(Mandatory)]
        [bool]$Required
    )

    $lastFailure = $null

    foreach ($candidate in $Candidates) {
        $command = Get-Command `
            -Name $candidate `
            -CommandType Application `
            -ErrorAction SilentlyContinue |
            Select-Object -First 1

        if ($null -eq $command) {
            continue
        }

        try {
            $output = @(& $command.Source @Arguments 2>&1)
            $exitCode = $LASTEXITCODE

            $version = (
                $output |
                ForEach-Object { $_.ToString().Trim() } |
                Where-Object { $_ }
            ) -join " "

            if ($null -eq $exitCode -or $exitCode -eq 0) {
                return [PSCustomObject]@{
                    Name       = $Name
                    Executable = $command.Source
                    Status     = "Available"
                    Version    = $version
                    Required   = $Required
                    Details    = "Dependency detected successfully."
                }
            }

            $lastFailure = [PSCustomObject]@{
                Executable = $command.Source
                ExitCode   = $exitCode
                Details    = $version
            }
        }
        catch {
            $lastFailure = [PSCustomObject]@{
                Executable = $command.Source
                ExitCode   = -1
                Details    = $_.Exception.Message
            }
        }
    }

    if ($null -ne $lastFailure) {
        return [PSCustomObject]@{
            Name       = $Name
            Executable = $lastFailure.Executable
            Status     = "Failed"
            Version    = ""
            Required   = $Required
            Details    = $lastFailure.Details
        }
    }

    return [PSCustomObject]@{
        Name       = $Name
        Executable = ""
        Status     = "Missing"
        Version    = ""
        Required   = $Required
        Details    = "No supported executable was found."
    }
}

$pythonCandidates = if ($IsWindows) {
    @("py", "python")
}
else {
    @("python3", "python")
}

$requirements = @(
    [PSCustomObject]@{
        Name = ".NET SDK"
        Candidates = @("dotnet")
        Arguments = @("--version")
        Required = $true
    },
    [PSCustomObject]@{
        Name = "Git"
        Candidates = @("git")
        Arguments = @("--version")
        Required = $true
    },
    [PSCustomObject]@{
        Name = "Python"
        Candidates = $pythonCandidates
        Arguments = @("--version")
        Required = $true
    },
    [PSCustomObject]@{
        Name = "pytest"
        Candidates = @("pytest")
        Arguments = @("--version")
        Required = $true
    },
    [PSCustomObject]@{
        Name = "PowerShell"
        Candidates = @("pwsh")
        Arguments = @("--version")
        Required = $true
    },
    [PSCustomObject]@{
        Name = "Docker"
        Candidates = @("docker")
        Arguments = @("--version")
        Required = $false
    }
)

Write-Host "=========================================="
Write-Host " Windows Test Environment Manager"
Write-Host " PowerShell Environment Inspection"
Write-Host "=========================================="

$results = @(
    foreach ($requirement in $requirements) {
        $result = Get-ToolResult `
            -Name $requirement.Name `
            -Candidates $requirement.Candidates `
            -Arguments $requirement.Arguments `
            -Required $requirement.Required

        $label = switch ($result.Status) {
            "Available" { "OK" }
            "Missing"   { "MISSING" }
            "Failed"    { "FAILED" }
            default     { "UNKNOWN" }
        }

        Write-Host "[$label] $($result.Name)"

        if ($result.Executable) {
            Write-Host "  Executable: $($result.Executable)"
        }

        if ($result.Version) {
            Write-Host "  Version: $($result.Version)"
        }

        Write-Host "  Details: $($result.Details)"

        $result
    }
)

$manifest = [PSCustomObject]@{
    SchemaVersion = 1
    CapturedAtUtc = [DateTimeOffset]::UtcNow.ToString("O")
    MachineName = [Environment]::MachineName
    OperatingSystem = [System.Runtime.InteropServices.RuntimeInformation]::OSDescription
    Architecture = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    PowerShellVersion = $PSVersionTable.PSVersion.ToString()
    Dependencies = $results
}

$directory = Split-Path -Parent $manifestPath

if ($directory) {
    New-Item -ItemType Directory -Path $directory -Force |
        Out-Null
}

$json = $manifest | ConvertTo-Json -Depth 6

[System.IO.File]::WriteAllText(
    $manifestPath,
    $json,
    [System.Text.UTF8Encoding]::new($false)
)

$requiredIssues = @(
    $results | Where-Object {
        $_.Required -and $_.Status -ne "Available"
    }
).Count

Write-Host ""
Write-Host "=========================================="
Write-Host "Dependencies checked: $($results.Count)"
Write-Host "Required dependency issues: $requiredIssues"
Write-Host "Manifest: $manifestPath"
Write-Host "=========================================="

if ($requiredIssues -gt 0) {
    exit 1
}

exit 0
