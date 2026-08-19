param(
    [string]$Solution = "ChargerStatistics.slnx",
    [string]$ApiProject = "src/ChargerStatistics.Api/ChargerStatistics.Api.csproj",
    [switch]$IncludeTransitive,
    [switch]$HighestMinor,
    [switch]$TestOpenApiMajor,
    [string]$OpenApiTestVersion = "3.9.0",
    [string]$StableOpenApiVersion = "2.11.0"
)

$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$solutionPath = Join-Path $root $Solution
$apiProjectPath = Join-Path $root $ApiProject
$centralPackagesPath = Join-Path $root "Directory.Packages.props"

function Invoke-DotNet {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    Write-Host ""
    Write-Host "> dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet command failed: dotnet $($Arguments -join ' ')"
    }
}

function Set-MicrosoftOpenApiVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Version
    )

    [xml]$xml = Get-Content -Path $centralPackagesPath
    $packageNode = $xml.Project.ItemGroup.PackageVersion |
        Where-Object { $_.Include -eq "Microsoft.OpenApi" } |
        Select-Object -First 1

    if (-not $packageNode) {
        throw "Could not find PackageVersion Include='Microsoft.OpenApi' in Directory.Packages.props"
    }

    $packageNode.Version = $Version
    $xml.Save($centralPackagesPath)
}

function Get-MicrosoftOpenApiVersion {
    [xml]$xml = Get-Content -Path $centralPackagesPath
    $packageNode = $xml.Project.ItemGroup.PackageVersion |
        Where-Object { $_.Include -eq "Microsoft.OpenApi" } |
        Select-Object -First 1

    if (-not $packageNode) {
        throw "Could not find PackageVersion Include='Microsoft.OpenApi' in Directory.Packages.props"
    }

    return [string]$packageNode.Version
}

if (-not (Test-Path $solutionPath)) {
    throw "Solution file not found: $solutionPath"
}

if (-not (Test-Path $apiProjectPath)) {
    throw "API project file not found: $apiProjectPath"
}

if (-not (Test-Path $centralPackagesPath)) {
    throw "Central package file not found: $centralPackagesPath"
}

Push-Location $root
try {
    Write-Host "Dependency check root: $root"

    $outdatedArgs = @("list", $solutionPath, "package", "--outdated")
    if ($IncludeTransitive) {
        $outdatedArgs += "--include-transitive"
    }
    if ($HighestMinor) {
        $outdatedArgs += "--highest-minor"
    }

    Invoke-DotNet -Arguments $outdatedArgs

    if ($TestOpenApiMajor) {
        $currentVersion = Get-MicrosoftOpenApiVersion
        Write-Host ""
        Write-Host "Current Microsoft.OpenApi: $currentVersion"
        Write-Host "Testing Microsoft.OpenApi major candidate: $OpenApiTestVersion"

        $needsRevert = $false
        try {
            Set-MicrosoftOpenApiVersion -Version $OpenApiTestVersion
            $needsRevert = $true

            Invoke-DotNet -Arguments @("build", $apiProjectPath)
            Write-Host ""
            Write-Host "OpenAPI major test passed for version $OpenApiTestVersion"
        }
        catch {
            Write-Host ""
            Write-Host "OpenAPI major test failed for version $OpenApiTestVersion"
            Write-Host $_.Exception.Message
        }
        finally {
            if ($needsRevert) {
                Set-MicrosoftOpenApiVersion -Version $StableOpenApiVersion
                Write-Host ""
                Write-Host "Restored Microsoft.OpenApi to stable version $StableOpenApiVersion"
            }

            Invoke-DotNet -Arguments @("build", $solutionPath)
        }
    }
}
finally {
    Pop-Location
}
