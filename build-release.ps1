[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    [switch]$SkipInstallerBuild
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$projectFile = Join-Path $root 'DTToolKit\DTToolKit.csproj'
[xml]$projectXml = Get-Content -Raw -LiteralPath $projectFile
$applicationVersion = @($projectXml.Project.PropertyGroup.Version | Where-Object { $_ })[0]
if ([string]::IsNullOrWhiteSpace($applicationVersion)) {
    throw 'The DTToolKit version could not be read from the project file.'
}

$releaseDirectory = Join-Path $root 'Release'
$sourceArchive = Join-Path $releaseDirectory "DTToolKit-Source-$applicationVersion.zip"
$setupSource = Join-Path $root "Installer\Output\DTToolKit-Setup-$applicationVersion-Beta.exe"
$setupDestination = Join-Path $releaseDirectory "DTToolKit-Setup-$applicationVersion.exe"

if (-not $SkipInstallerBuild) {
    & (Join-Path $root 'build-installer.ps1') -Configuration $Configuration
    if ($LASTEXITCODE -ne 0) {
        throw "Installer build failed with exit code $LASTEXITCODE."
    }
}
elseif (-not (Test-Path -LiteralPath $setupSource -PathType Leaf)) {
    throw "The existing installer was not found: $setupSource"
}

$rootPath = [System.IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
$releasePath = [System.IO.Path]::GetFullPath($releaseDirectory)
if (-not $releasePath.StartsWith($rootPath, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to clean a release directory outside the project: $releasePath"
}
if (Test-Path -LiteralPath $releasePath) {
    Remove-Item -LiteralPath $releasePath -Recurse -Force
}
New-Item -ItemType Directory -Path $releasePath -Force | Out-Null

Push-Location $root
try {
    & tar.exe -a -c -f $sourceArchive `
        --exclude=.git `
        --exclude=.vs `
        --exclude=.dotnet-cli `
        --exclude=artifacts `
        --exclude=Release `
        --exclude=DTToolKit/bin `
        --exclude=DTToolKit/obj `
        --exclude=DTToolKit.SystemInformationTests/bin `
        --exclude=DTToolKit.SystemInformationTests/obj `
        --exclude=Installer/Output `
        .github DTToolKit DTToolKit.SystemInformationTests Installer tools build-installer.ps1 build-release.ps1 DTToolKit.sln LICENSE LICENSE-MIT.md THIRD-PARTY-NOTICES.md UPSTREAM.md README.md .gitattributes .gitignore
    if ($LASTEXITCODE -ne 0) {
        throw "Source archive creation failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

Copy-Item -LiteralPath $setupSource -Destination $setupDestination -Force

Write-Host "Source:    $sourceArchive"
Write-Host "Installer: $setupDestination"
