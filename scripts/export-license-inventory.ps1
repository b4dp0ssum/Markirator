<#
.SYNOPSIS
    Exports declared NuGet licenses from the restored solution without changing packages.
.DESCRIPTION
    Reads project.assets.json and the exact installed .nuspec files.
    This is an inventory, not a compatibility decision or a complete native-code SBOM.
    Run dotnet restore MarkiratorSolution.slnx -r win-x64 before using it.
#>
param(
    [string]$OutputPath = "docs/dependency-licenses.md"
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path $PSScriptRoot -Parent
$projects = [ordered]@{
    A = 'Markirator.App'
    C = 'Markirator.Core'
    T = 'Markirator.Tests'
    S = 'Markirator.ScreenshotTests'
}
$packages = @{}
$projectCounts = @{}

foreach ($code in $projects.Keys) {
    $project = $projects[$code]
    $assetsPath = Join-Path $solutionRoot "$project/obj/project.assets.json"
    if (-not (Test-Path $assetsPath -PathType Leaf)) {
        throw "Restore the solution first: $project/obj/project.assets.json is missing."
    }

    $assets = Get-Content $assetsPath -Raw | ConvertFrom-Json -AsHashtable
    $directPackages = @{}
    foreach ($framework in $assets.project.frameworks.Values) {
        foreach ($name in $framework.dependencies.Keys) {
            $directPackages[$name] = $true
        }
    }

    $projectCounts[$code] = 0
    foreach ($entry in $assets.libraries.GetEnumerator()) {
        if ($entry.Value.type -ne 'package') {
            continue
        }

        $projectCounts[$code]++
        if (-not $packages.ContainsKey($entry.Key)) {
            $directory = $null
            foreach ($root in $assets.packageFolders.Keys) {
                $candidate = Join-Path $root $entry.Value.path
                if (Test-Path $candidate -PathType Container) {
                    $directory = $candidate
                    break
                }
            }

            if (-not $directory) {
                throw "Restored package is missing from the package folders: $($entry.Key)"
            }

            $nuspec = Get-ChildItem $directory -Filter '*.nuspec' | Select-Object -First 1
            if (-not $nuspec) {
                throw "Package metadata is missing: $($entry.Key)"
            }

            [xml]$xml = Get-Content $nuspec.FullName -Raw
            $metadata = $xml.package.metadata
            $declaration = if ($metadata.license) {
                "$($metadata.license.type): $($metadata.license.InnerText)"
            } elseif ($metadata.licenseUrl) {
                "url: $($metadata.licenseUrl)"
            } else {
                'MISSING'
            }

            $packages[$entry.Key] = [pscustomobject]@{
                Id = [string]$metadata.id
                Version = [string]$metadata.version
                Declaration = $declaration
                Direct = [System.Collections.Generic.List[string]]::new()
                Projects = [System.Collections.Generic.List[string]]::new()
            }
        }

        $package = $packages[$entry.Key]
        $package.Projects.Add($code)
        if ($directPackages.ContainsKey($package.Id)) {
            $package.Direct.Add($code)
        }
    }
}

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('# Declared NuGet License Inventory')
$lines.Add('')
$lines.Add('Generated from restored `project.assets.json` files and the exact installed `.nuspec` files.')
$lines.Add('Regenerate with PowerShell 7: `pwsh -File scripts/export-license-inventory.ps1`.')
$lines.Add('See [license-audit.md](license-audit.md) for reviewed license texts, obligations, and limitations.')
$lines.Add('')
$lines.Add('A = App; C = Core; T = Tests; S = ScreenshotTests.')
$lines.Add('Direct lists projects declaring the package; restored in includes transitive dependencies.')
$lines.Add('A restored package is not proof that its files are included in a Release ZIP.')
$lines.Add('Framework runtime packs, fonts, embedded native components, and downloaded weights need separate review.')
$lines.Add('')
$lines.Add("Unique package/version pairs: **$($packages.Count)**.")
foreach ($code in $projects.Keys) {
    $lines.Add("- ${code}: $($projectCounts[$code]) restored package/version pairs.")
}
$lines.Add('')
$lines.Add('| Package | Version | Declared license | Direct | Restored in |')
$lines.Add('|---------|---------|------------------|--------|-------------|')

foreach ($package in $packages.Values | Sort-Object Id, Version) {
    $url = "https://www.nuget.org/packages/$($package.Id)/$($package.Version)"
    $declaration = $package.Declaration.Replace('|', '\|')
    $direct = if ($package.Direct.Count -gt 0) { $package.Direct -join ', ' } else { '-' }
    $graphs = $package.Projects -join ', '
    $lines.Add("| [$($package.Id)]($url) | $($package.Version) | $declaration | $direct | $graphs |")
}

if (-not [System.IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath = Join-Path $solutionRoot $OutputPath
}

[System.IO.File]::WriteAllLines($OutputPath, $lines, [System.Text.UTF8Encoding]::new($false))
Write-Host "Exported $($packages.Count) package/version pairs to $OutputPath."
