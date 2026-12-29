$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
& git -c "safe.directory=$repo" -C $repo config --local core.hooksPath .githooks
if ($LASTEXITCODE -ne 0) { throw 'Could not configure the repository hooks path.' }
Write-Output 'Installed pre-commit gates: Code Health 10.0, passing unit tests with coverage reports, and 100% Stryker mutation score for all three C# projects.'
