# Runs the .NET CLI with a workspace-local CLI home and NuGet folder, because
# the session sandbox does not allow writes to %USERPROFILE%\.dotnet or
# %USERPROFILE%\.nuget. No external packages are required by this solution.
param(
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]] $Arguments
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_HOME = Join-Path $root '.cache\dotnet-home'
$env:NUGET_PACKAGES = Join-Path $root '.cache\nuget'

& dotnet @Arguments
exit $LASTEXITCODE
