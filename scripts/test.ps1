$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repo
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_CLI_HOME = Join-Path $repo '.tools/cli-home'
$env:NUGET_PACKAGES = Join-Path $repo '.tools/packages'
$sdkExecutable = Join-Path $repo '.tools/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $sdkExecutable)) { $sdkExecutable = 'dotnet' }
& $sdkExecutable build ProConReconnect.sln --configuration Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& $sdkExecutable test ProConReconnect.sln --configuration Release --no-build --nologo
if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed.' }
$cli = Join-Path $repo 'src/ProConReconnect.Cli/bin/Release/net10.0-windows10.0.26100.0/procon.dll'
foreach ($case in @(
    @{ Arguments = @('--help'); Expected = 0 },
    @{ Arguments = @('repair', '--yes'); Expected = 60 },
    @{ Arguments = @('status', '--device', '000000000000'); Expected = 60 },
    @{ Arguments = @('status', '--show-addresses'); Expected = 60 },
    @{ Arguments = @('diagnose', '--seconds', '0'); Expected = 60 },
    @{ Arguments = @('discover', '--seconds', '61'); Expected = 60 },
    @{ Arguments = @('status', '--device'); Expected = 60 },
    @{ Arguments = @('status', '--device', 'A1B2C3D41234', '--device', 'E1F2A3B41234'); Expected = 60 }
)) {
    $caseArguments = $case.Arguments
    $captured = & $sdkExecutable $cli @caseArguments
    if ($LASTEXITCODE -ne $case.Expected) { throw "Unexpected exit code for $caseArguments : $LASTEXITCODE" }
    if ($captured -match 'A1B2C3D41234|E1F2A3B41234|000000000000') { throw 'CLI leaked an address.' }
}
Write-Output 'Passed 8 CLI validation scenarios. No Bluetooth settings were changed.'
exit 0
