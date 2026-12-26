# Build the release version of Markirator.App and package it as an archive

param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$OutputPath = ".\build\release",
    [switch]$SkipArchive,
    [switch]$IncludeModels
)

$ErrorActionPreference = "Stop"

# Paths
$SolutionRoot = $PSScriptRoot
$ProjectPath = Join-Path $SolutionRoot "Markirator.App\Markirator.App.csproj"

# Read the effective MSBuild version shared by the application and all other projects.
Write-Host "Reading version from MSBuild..." -ForegroundColor Cyan
$versionOutput = dotnet msbuild $ProjectPath -nologo -getProperty:Version
if ($LASTEXITCODE -ne 0) {
    throw "Cannot read the application version from MSBuild."
}

$Version = ($versionOutput -join "`n").Trim()
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Unexpected application version: '$Version'."
}

# Get the current timestamp
$Timestamp = Get-Date -Format "yyyyMMdd-HHmmss"

$AppName = "Markirator"
$ArchiveName = "${AppName}-${Version}-${Timestamp}"
if (-not [System.IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath = Join-Path $SolutionRoot $OutputPath
}
$PublishDir = Join-Path $OutputPath "publish"
$ArchivePath = Join-Path $OutputPath "${ArchiveName}.zip"

Write-Host "========================================" -ForegroundColor Green
Write-Host "Building release version of $AppName" -ForegroundColor Green
Write-Host "Version: $Version" -ForegroundColor Green
Write-Host "Build time: $Timestamp" -ForegroundColor Green
Write-Host "Configuration: $Configuration" -ForegroundColor Green
Write-Host "Runtime: $Runtime" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green

# Clean the previous publish output (keep archives)
if (Test-Path $PublishDir) {
    Write-Host "Cleaning up the previous publish..." -ForegroundColor Cyan
    Remove-Item $PublishDir -Recurse -Force
}

New-Item -ItemType Directory -Path $PublishDir -Force | Out-Null

# Build and publish.
#
# Do NOT enable PublishSingleFile: appsettings.json, nlog.config, and the models\
# directory must be next to the executable (Install-Models.ps1 edits appsettings.json
# in the application directory), and ONNX Runtime / FaceONNX / FFmpeg use native libraries.
#
# Do NOT enable PublishTrimmed: LINQ2DB, Avalonia, and YoloDotNet use reflection,
# which ILLink cannot detect, so it removes required members. The saving is only ~12%:
# native DLLs and models embedded in FaceONNX account for most of the size and are not trimmed.
Write-Host "Building the project..." -ForegroundColor Cyan
dotnet publish $ProjectPath `
    -c $Configuration `
    -r $Runtime `
    -o $PublishDir `
    --self-contained true `
    -p:PublishReadyToRun=false `
    -p:PublishSingleFile=false `
    -p:PublishTrimmed=false `
    -p:DebugType=None `
    -p:DebugSymbols=false

if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed!" -ForegroundColor Red
    Write-Host ""
    Write-Host "Press any key to finish..." -ForegroundColor Gray
    if (-not [System.Console]::IsInputRedirected) { [void][System.Console]::ReadKey($true) }
    exit $LASTEXITCODE
}

# Check required configuration files
foreach ($required in @("Markirator.App.exe", "appsettings.json", "nlog.config")) {
    if (-not (Test-Path (Join-Path $PublishDir $required))) {
        Write-Host "$required is missing from the publish output!" -ForegroundColor Red
        Write-Host ""
        Write-Host "Press any key to finish..." -ForegroundColor Gray
        if (-not [System.Console]::IsInputRedirected) { [void][System.Console]::ReadKey($true) }
        exit 1
    }
}

# Include the project license in every release; do not silently skip it.
$licensePath = Join-Path $SolutionRoot "LICENSE"
if (-not (Test-Path $licensePath -PathType Leaf)) {
    throw "LICENSE is missing from the repository root."
}
Copy-Item $licensePath -Destination $PublishDir -Force

# Include readable font and icon notices without downloading anything at build time.
& (Join-Path $SolutionRoot "scripts/copy-font-licenses.ps1") -PublishDirectory $PublishDir

# Copy the model installer and README to the output directory
foreach ($extraFile in @("Install-Models.ps1", "Install-Models.bat", "README.md")) {
    $sourcePath = Join-Path $SolutionRoot $extraFile
    if (Test-Path $sourcePath) {
        Write-Host "Copying $extraFile..." -ForegroundColor Cyan
        Copy-Item $sourcePath -Destination $PublishDir -Force
    } else {
        Write-Host "$extraFile not found, skipping copy." -ForegroundColor Yellow
    }
}

$PublishSizeMb = [math]::Round((Get-ChildItem $PublishDir -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1MB, 1)
Write-Host "Publish size: $PublishSizeMb MB" -ForegroundColor DarkGray

# Create the ZIP archive
if ($SkipArchive) {
    Write-Host "Archive creation skipped (-SkipArchive)." -ForegroundColor Yellow
    $ArchivePath = $PublishDir
} else {
    if (-not $PSBoundParameters.ContainsKey('IncludeModels')) {
        do {
            $answer = (Read-Host "Include the models directory in the archive? [y/N]").Trim()
            if ($answer -notmatch '^(y|yes|n|no)?$') {
                Write-Host "Please enter y or n (Enter = no)." -ForegroundColor Yellow
            }
        } while ($answer -notmatch '^(y|yes|n|no)?$')

        $IncludeModels = $answer -match '^(y|yes)$'
    }

    # Filter only the ZIP inputs; keep published and source models untouched.
    $archiveItems = @(Get-ChildItem -LiteralPath $PublishDir | Where-Object {
        $IncludeModels -or $_.Name -ine 'models'
    } | Select-Object -ExpandProperty FullName)

    Write-Host "Include models in archive: $([bool]$IncludeModels)" -ForegroundColor DarkGray
    Write-Host "Creating archive: $ArchiveName.zip" -ForegroundColor Cyan
    Compress-Archive -LiteralPath $archiveItems -DestinationPath $ArchivePath -Force
}

Write-Host "========================================" -ForegroundColor Green
Write-Host "Build completed successfully!" -ForegroundColor Green
Write-Host "Result: $ArchivePath" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green

Write-Host ""
Write-Host "Press any key to finish..." -ForegroundColor Gray
if (-not [System.Console]::IsInputRedirected) { [void][System.Console]::ReadKey($true) }
