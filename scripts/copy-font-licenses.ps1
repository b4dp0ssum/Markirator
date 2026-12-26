param(
    [Parameter(Mandatory = $true)]
    [string]$PublishDirectory,
    [string]$SourceDirectory = (Join-Path (Split-Path $PSScriptRoot -Parent) 'licenses/fonts')
)

$ErrorActionPreference = 'Stop'
$manifestPath = Join-Path $SourceDirectory 'sources.json'
if (-not (Test-Path $manifestPath -PathType Leaf)) {
    throw 'Font license manifest is missing: licenses/fonts/sources.json.'
}

$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
if (-not $manifest.files) {
    throw 'Font license manifest contains no license files.'
}

$relativePaths = @('README.md', 'sources.json') + @($manifest.files.path)
foreach ($relativePath in $relativePaths) {
    $sourcePath = Join-Path $SourceDirectory $relativePath
    if (-not (Test-Path $sourcePath -PathType Leaf) -or (Get-Item $sourcePath).Length -eq 0) {
        throw "Font license file is missing or empty: $relativePath"
    }
}

# Validate all notices before copying anything. Only checked-in files are used.
$destination = Join-Path $PublishDirectory 'licenses/fonts'
foreach ($relativePath in $relativePaths) {
    $sourcePath = Join-Path $SourceDirectory $relativePath
    $destinationPath = Join-Path $destination $relativePath
    New-Item -ItemType Directory -Path (Split-Path $destinationPath -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $sourcePath -Destination $destinationPath -Force
}

Write-Host "Copied $($relativePaths.Count) font license and notice files to licenses/fonts/."
