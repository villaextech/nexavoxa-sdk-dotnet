<#
.SYNOPSIS
Installs the packed NexaVoxa .nupkg into a new console app, for each target framework, and runs
scripts/smoke/Program.cs in it.

.DESCRIPTION
Each app is made in a new temporary folder with its own NuGet package folder, so the package is
installed from the .nupkg, never from a cache or from the source tree. The program makes no
network request.

.PARAMETER PackageDir
The folder holding NexaVoxa.<version>.nupkg (the output of dotnet pack).

.PARAMETER Frameworks
The target frameworks to check, e.g. net8.0, net10.0, net48 (net48 needs Windows).

.PARAMETER Offline
Restore without the network: the other packages (System.Text.Json and the like) come from this
machine's NuGet package folder instead of nuget.org.

.EXAMPLE
dotnet pack src/NexaVoxa -c Release -o artifacts
pwsh scripts/smoke.ps1 -PackageDir artifacts -Frameworks net8.0,net48 -Offline
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string] $PackageDir,
    [string[]] $Frameworks = @('net8.0'),
    [switch] $Offline
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$feed = (Resolve-Path $PackageDir).Path

[xml] $project = Get-Content (Join-Path $root 'src/NexaVoxa/NexaVoxa.csproj')
$version = @($project.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
$nupkg = Join-Path $feed "NexaVoxa.$version.nupkg"
if (-not (Test-Path $nupkg)) {
    throw "No ${nupkg}: run dotnet pack first."
}

$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'

$sources = @("<add key=`"local`" value=`"$feed`" />")
if ($Offline) {
    $globalPackages = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
    $sources += "<add key=`"machine`" value=`"$($globalPackages.Trim())`" />"
}
else {
    $sources += '<add key="nuget.org" value="https://api.nuget.org/v3/index.json" />'
}

$vectors = Join-Path $root 'tests/fixtures/webhook-vectors.json'
$failed = @()
foreach ($framework in $Frameworks) {
    # The app and its package folder sit side by side: a package folder inside the app's folder
    # would be globbed into the build, which no real app does.
    $work = Join-Path ([IO.Path]::GetTempPath()) ("nexavoxa-smoke-" + [Guid]::NewGuid().ToString('N'))
    $app = Join-Path $work 'app'
    New-Item -ItemType Directory -Path $app | Out-Null
    Write-Host "== $framework in $work"

    Set-Content -Path (Join-Path $work 'nuget.config') -Value @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    $($sources -join "`n    ")
  </packageSources>
</configuration>
"@

    $frameworkReferences = ''
    if ($framework -like 'net4*') {
        # The program uses HttpClient itself, which a .NET Framework app references by name.
        $frameworkReferences = '<PackageReference Include="Microsoft.NETFramework.ReferenceAssemblies" Version="1.0.3" PrivateAssets="all" /><Reference Include="System.Net.Http" />'
    }

    Set-Content -Path (Join-Path $app 'Smoke.csproj') -Value @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>$framework</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <RestorePackagesPath>$work/packages</RestorePackagesPath>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="NexaVoxa" Version="$version" />
    $frameworkReferences
  </ItemGroup>
</Project>
"@
    Copy-Item (Join-Path $PSScriptRoot 'smoke/Program.cs') (Join-Path $app 'Program.cs')

    # Outside the repository, so its Directory.Build.props and global.json do not apply. The
    # nuget.config one folder up applies.
    Push-Location $app
    try {
        dotnet restore --nologo
        if ($LASTEXITCODE -ne 0) { throw "restore failed for $framework" }
        $installed = Join-Path $work "packages/nexavoxa/$version/nexavoxa.$version.nupkg"
        if (-not (Test-Path $installed)) { throw "NexaVoxa $version was not installed from the .nupkg" }
        $expected = (Get-FileHash $nupkg -Algorithm SHA256).Hash
        $actual = (Get-FileHash $installed -Algorithm SHA256).Hash
        if ($expected -ne $actual) { throw "The installed NexaVoxa is not the packed one" }

        # A warning the package causes in a consumer's build (a version conflict, say) fails too.
        dotnet build --no-restore --nologo -c Release -warnaserror
        if ($LASTEXITCODE -ne 0) { throw "The app did not build for $framework" }
        dotnet run --no-build -c Release -- $vectors
        if ($LASTEXITCODE -ne 0) { $failed += $framework }
    }
    finally {
        Pop-Location
        Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
    }
}

if ($failed.Count -gt 0) {
    throw "Smoke check failed for: $($failed -join ', ')"
}

Write-Host "Smoke check passed for: $($Frameworks -join ', ')"
