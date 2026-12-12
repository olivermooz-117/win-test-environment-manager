[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDirectory = $PSScriptRoot

$files = @(
    Get-ChildItem `
        -Path $scriptDirectory `
        -Filter "*.ps1" `
        -File
)

if ($files.Count -eq 0) {
    throw "No PowerShell scripts were found."
}

$failed = 0

foreach ($file in $files) {
    $tokens = $null
    $errors = $null

    [System.Management.Automation.Language.Parser]::ParseFile(
        $file.FullName,
        [ref]$tokens,
        [ref]$errors
    ) | Out-Null

    if ($errors.Count -gt 0) {
        Write-Host "FAILED: $($file.Name)" -ForegroundColor Red

        foreach ($errorRecord in $errors) {
            Write-Host $errorRecord.Message -ForegroundColor Red
        }

        $failed++
    }
    else {
        Write-Host "PASSED: $($file.Name)" -ForegroundColor Green
    }
}

Write-Host ""
Write-Host "Scripts checked: $($files.Count)"
Write-Host "Failed scripts: $failed"

if ($failed -gt 0) {
    exit 1
}

exit 0
