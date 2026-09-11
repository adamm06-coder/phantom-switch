param([switch]$Clipboard)
$ErrorActionPreference = 'Stop'
$keys = @('DOTNET_CLI_HOME','DOTNET_CLI_TELEMETRY_OPTOUT','DOTNET_GENERATE_ASPNET_CERTIFICATE','DOTNET_ADD_GLOBAL_TOOLS_TO_PATH','NUGET_PACKAGES','APPDATA')
$previous = @{}
foreach ($key in $keys) { $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }
try {
    $env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.build\dotnet'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
    $env:NUGET_PACKAGES = Join-Path $PSScriptRoot '.build\nuget'
    $env:APPDATA = Join-Path $PSScriptRoot '.build\profile'
    $project = Join-Path $PSScriptRoot 'tests\PhantomSwitch.Tests\PhantomSwitch.Tests.csproj'
    & dotnet restore $project --configfile (Join-Path $PSScriptRoot 'NuGet.Config')
    if ($LASTEXITCODE -ne 0) { throw 'Test restore failed.' }
    $testOutput = Join-Path $PSScriptRoot ('test-results\' + [Guid]::NewGuid().ToString('N'))
    $extra = if ($Clipboard) { @('--clipboard') } else { @() }
    & dotnet run --project $project -c Release --no-restore -- $testOutput @extra
    if ($LASTEXITCODE -ne 0) { throw "Verification failed. Review console output. Artifacts: $testOutput" }
    Write-Output "Verification artifacts: $testOutput"
} finally {
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process') }
}
