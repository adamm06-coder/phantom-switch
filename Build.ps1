param([switch]$FrameworkDependent)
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
    $project = Join-Path $PSScriptRoot 'src\PhantomSwitch.App\PhantomSwitch.App.csproj'
    $config = Join-Path $PSScriptRoot 'NuGet.Config'
    $output = Join-Path $PSScriptRoot $(if ($FrameworkDependent) { 'dist\framework-dependent' } else { 'dist\win-x64' })
    $selfContained = if ($FrameworkDependent) { 'false' } else { 'true' }
    & dotnet publish $project -c Release -r win-x64 --self-contained $selfContained "-p:RestoreConfigFile=$config" -o $output --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Write-Output "Launch: $output\PhantomSwitch.exe"
} finally {
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process') }
}
