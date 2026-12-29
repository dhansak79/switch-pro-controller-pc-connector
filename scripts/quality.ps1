param(
    [string]$ToolRoot,
    [string]$ReportDirectory
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repo
if (-not $ToolRoot) { $ToolRoot = Join-Path $repo '.tools' }
if (-not $ReportDirectory) { $ReportDirectory = Join-Path $repo ('.artifacts/quality/' + [Guid]::NewGuid().ToString('N')) }
$ReportDirectory = [IO.Path]::GetFullPath($ReportDirectory)
New-Item -ItemType Directory -Force $ReportDirectory | Out-Null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_CLI_HOME = Join-Path $ToolRoot 'cli-home'
$env:NUGET_PACKAGES = Join-Path $ToolRoot 'packages'
$sdkExecutable = Join-Path $ToolRoot 'dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $sdkExecutable)) { $sdkExecutable = 'dotnet' }
$env:PATH = (Split-Path -Parent (Get-Command $sdkExecutable).Source) + [IO.Path]::PathSeparator + $env:PATH
& $sdkExecutable tool restore
if ($LASTEXITCODE -ne 0) { throw 'Pinned quality tools could not be restored.' }
& $sdkExecutable test ProConReconnect.sln --configuration Release --settings coverage.runsettings --collect 'XPlat Code Coverage' --results-directory (Join-Path $ReportDirectory 'test-results') --logger trx --nologo
if ($LASTEXITCODE -ne 0) { throw 'Unit tests or coverage collection failed.' }
$coverageFiles = Get-ChildItem -LiteralPath (Join-Path $ReportDirectory 'test-results') -Filter 'coverage.cobertura.xml' -Recurse
if (-not $coverageFiles) { throw 'No unit test coverage reports were produced.' }
$coverageReportPaths = ($coverageFiles | Select-Object -ExpandProperty FullName) -join ';'
$coverageOutput = Join-Path $ReportDirectory 'coverage'
$reportArguments = @("-reports:$coverageReportPaths", "-targetdir:$coverageOutput", '-reporttypes:Html;TextSummary;Cobertura')
& $sdkExecutable tool run reportgenerator -- @reportArguments
if ($LASTEXITCODE -ne 0) { throw 'Coverage report generation failed.' }
Get-Content -LiteralPath (Join-Path $ReportDirectory 'coverage/Summary.txt')
Write-Output ('Coverage HTML: ' + (Join-Path $ReportDirectory 'coverage/index.html'))
& $sdkExecutable tool run dotnet-stryker -- --config-file stryker-config.json --output (Join-Path $ReportDirectory 'mutation')
$mutationExitCode = $LASTEXITCODE
Write-Output ('Mutation reports: ' + (Join-Path $ReportDirectory 'mutation'))
& python (Join-Path $PSScriptRoot 'verify_mutation_report.py') (Join-Path $ReportDirectory 'mutation')
if ($LASTEXITCODE -ne 0) { throw 'Mutation report validation failed.' }
if ($mutationExitCode -ne 0) { throw 'Stryker failed: commits require a 100% mutation score across all three C# projects. Inspect the mutation report, improve the tests, stage fixes and retry.' }
