param(
    [string]$Configuration = "Release",
    [string]$Version = "",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$desktopProject = Join-Path $root "src\ChargerStatistics.Desktop\ChargerStatistics.Desktop.csproj"
$apiProject = Join-Path $root "src\ChargerStatistics.Api\ChargerStatistics.Api.csproj"
$webProject = Join-Path $root "src\ChargerStatistics.Web\ChargerStatistics.Web.csproj"
$publishDir = Join-Path $root "artifacts\publish\desktop"
$apiPublishDir = Join-Path $publishDir "api"
$webPublishDir = Join-Path $publishDir "web"
$installerScript = Join-Path $root "installer\ChargerStatistics.iss"
$installerOutDir = Join-Path $root "artifacts\installer"

function Get-GitTagVersion {
    try {
        $tag = (git -C $root describe --tags --abbrev=0 2>$null).Trim()
        if ([string]::IsNullOrWhiteSpace($tag)) {
            return $null
        }

        if ($tag.StartsWith("v", [System.StringComparison]::OrdinalIgnoreCase)) {
            $tag = $tag.Substring(1)
        }

        return $tag
    }
    catch {
        return $null
    }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    try {
        $projectVersion = (dotnet msbuild $desktopProject -nologo -getProperty:Version 2>$null | Select-Object -Last 1).Trim()
        if (-not [string]::IsNullOrWhiteSpace($projectVersion)) {
            $Version = $projectVersion
        }
    }
    catch {
    }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = Get-GitTagVersion
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = "1.0.0"
}

$fileSafeVersion = $Version -replace "[^0-9A-Za-z._-]", "-"
$outputBaseFilename = "ChargerStatistics-Setup-$fileSafeVersion"

New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
New-Item -ItemType Directory -Force -Path $apiPublishDir | Out-Null
New-Item -ItemType Directory -Force -Path $webPublishDir | Out-Null
New-Item -ItemType Directory -Force -Path $installerOutDir | Out-Null

Write-Host "Publishing desktop app..."
dotnet publish $desktopProject -c $Configuration -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $publishDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed."
}

Write-Host "Publishing API backend..."
dotnet publish $apiProject -c $Configuration -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $apiPublishDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed."
}

Write-Host "Publishing web server..."
dotnet publish $webProject -c $Configuration -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $webPublishDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed."
}

$iscc = (Get-Command iscc -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $commonIsccPaths = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )

    foreach ($candidate in $commonIsccPaths) {
        if (Test-Path $candidate) {
            $iscc = $candidate
            break
        }
    }
}

if (-not $iscc) {
    Write-Host ""
    Write-Host "Inno Setup compiler (iscc) was not found on PATH."
    Write-Host "Install Inno Setup 6, then run this script again to generate Setup.exe."
    Write-Host "Published app is ready in: $publishDir"
    exit 0
}

Write-Host "Building installer with Inno Setup..."
& $iscc "/DMyAppVersion=$Version" "/DPublishDir=$publishDir" "/DOutputBaseFilename=$outputBaseFilename" $installerScript
if ($LASTEXITCODE -ne 0) {
    throw "Installer build failed."
}

$installerExe = Join-Path $installerOutDir "$outputBaseFilename.exe"
Write-Host ""
Write-Host "Installer created: $installerExe"
