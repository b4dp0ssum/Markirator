<#
.SYNOPSIS
    Downloads tagger / detector / CLIP ONNX models for use in Markirator.
    Walks through every model type in turn (WD14 taggers from HuggingFace,
    then YOLO models via Ultralytics); each step can be skipped.

.PARAMETER AppDir
    Directory that contains appsettings.json and will host the models\ subfolder.
    Defaults to the script's own directory (matches the deployed app layout).
#>
param(
    [string]$AppDir = $PSScriptRoot
)

$ErrorActionPreference = 'Stop'

# TLS 1.2 required for HuggingFace on .NET Framework (Windows PowerShell 5.1)
[System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12

# ── Model catalogues ───────────────────────────────────────────────────────────

$WdModels = @(
    [PSCustomObject]@{
        Id      = 1
        Repo    = 'SmilingWolf/wd-eva02-large-tagger-v3'
        Name    = 'wd-eva02-large-tagger-v3'
        Display = 'WD EVA02 Large v3'
        Note    = 'Highest quality, largest model'
        SizeMB  = 1900
    }
    [PSCustomObject]@{
        Id      = 2
        Repo    = 'SmilingWolf/wd-vit-large-tagger-v3'
        Name    = 'wd-vit-large-tagger-v3'
        Display = 'WD ViT Large v3'
        Note    = 'High quality'
        SizeMB  = 1300
    }
    [PSCustomObject]@{
        Id      = 3
        Repo    = 'SmilingWolf/wd-vit-tagger-v3'
        Name    = 'wd-vit-tagger-v3'
        Display = 'WD ViT v3'
        Note    = 'Good quality, moderate size'
        SizeMB  = 352
    }
    [PSCustomObject]@{
        Id      = 4
        Repo    = 'SmilingWolf/wd-swinv2-tagger-v3'
        Name    = 'wd-swinv2-tagger-v3'
        Display = 'WD SwinV2 v3'
        Note    = 'Good quality, moderate size'
        SizeMB  = 354
    }
    [PSCustomObject]@{
        Id      = 5
        Repo    = 'SmilingWolf/wd-convnext-tagger-v3'
        Name    = 'wd-convnext-tagger-v3'
        Display = 'WD ConvNeXt v3'
        Note    = 'Fastest, smallest model'
        SizeMB  = 201
    }
)

# YOLO models — exported via 'yolo export' (ultralytics CLI, opset 17)
# Classification — ImageNet-1k (1 000 classes); Detection — COCO (80 classes)
# SizeMB is approximate ONNX size (the .pt download is similar or slightly larger)
$YoloModels = @(
    # ── YOLO26 Classification (recommended) ──────────────────────────────────────
    [PSCustomObject]@{
        Id      = 1
        Name    = 'yolo26n-cls'
        Display = 'YOLO26n Classification'
        Note    = 'ImageNet-1k · 1 000 classes · fastest'
        Mode    = 'Classification'
        PtName  = 'yolo26n-cls.pt'
        SizeMB  = 6
    }
    [PSCustomObject]@{
        Id      = 2
        Name    = 'yolo26s-cls'
        Display = 'YOLO26s Classification'
        Note    = 'ImageNet-1k · 1 000 classes · fast'
        Mode    = 'Classification'
        PtName  = 'yolo26s-cls.pt'
        SizeMB  = 22
    }
    [PSCustomObject]@{
        Id      = 3
        Name    = 'yolo26m-cls'
        Display = 'YOLO26m Classification'
        Note    = 'ImageNet-1k · 1 000 classes · balanced'
        Mode    = 'Classification'
        PtName  = 'yolo26m-cls.pt'
        SizeMB  = 86
    }
    # ── YOLO26 Object Detection (recommended) ────────────────────────────────────
    [PSCustomObject]@{
        Id      = 4
        Name    = 'yolo26n'
        Display = 'YOLO26n Detection'
        Note    = 'COCO · 80 classes · fastest'
        Mode    = 'ObjectDetection'
        PtName  = 'yolo26n.pt'
        SizeMB  = 11
    }
    [PSCustomObject]@{
        Id      = 5
        Name    = 'yolo26s'
        Display = 'YOLO26s Detection'
        Note    = 'COCO · 80 classes · fast'
        Mode    = 'ObjectDetection'
        PtName  = 'yolo26s.pt'
        SizeMB  = 37
    }
    [PSCustomObject]@{
        Id      = 6
        Name    = 'yolo26m'
        Display = 'YOLO26m Detection'
        Note    = 'COCO · 80 classes · balanced'
        Mode    = 'ObjectDetection'
        PtName  = 'yolo26m.pt'
        SizeMB  = 150
    }
    # ── YOLO11 Classification (older) ────────────────────────────────────────────
    [PSCustomObject]@{
        Id      = 7
        Name    = 'yolo11n-cls'
        Display = 'YOLO11n Classification'
        Note    = 'ImageNet-1k · 1 000 classes · fastest'
        Mode    = 'Classification'
        PtName  = 'yolo11n-cls.pt'
        SizeMB  = 6
    }
    [PSCustomObject]@{
        Id      = 8
        Name    = 'yolo11s-cls'
        Display = 'YOLO11s Classification'
        Note    = 'ImageNet-1k · 1 000 classes · fast'
        Mode    = 'Classification'
        PtName  = 'yolo11s-cls.pt'
        SizeMB  = 22
    }
    # ── YOLO11 Object Detection (older) ──────────────────────────────────────────
    [PSCustomObject]@{
        Id      = 9
        Name    = 'yolo11n'
        Display = 'YOLO11n Detection'
        Note    = 'COCO · 80 classes · fastest'
        Mode    = 'ObjectDetection'
        PtName  = 'yolo11n.pt'
        SizeMB  = 11
    }
    [PSCustomObject]@{
        Id      = 10
        Name    = 'yolo11s'
        Display = 'YOLO11s Detection'
        Note    = 'COCO · 80 classes · fast'
        Mode    = 'ObjectDetection'
        PtName  = 'yolo11s.pt'
        SizeMB  = 37
    }
)

# Qdrant is a vector database for semantic and face search.
# The Windows build is available in GitHub releases as a single ZIP containing qdrant.exe;
# config\config.yaml is not included and is downloaded separately from the repository at the same tag.
$QdrantAsset       = 'qdrant-x86_64-pc-windows-msvc.zip'
$QdrantReleasesApi = 'https://api.github.com/repos/qdrant/qdrant/releases/latest'
$QdrantConfigUrl   = 'https://raw.githubusercontent.com/qdrant/qdrant/{0}/config/config.yaml'
$QdrantFallbackTag = 'v1.19.0'
$QdrantSizeMB      = 30

# ── Helpers ────────────────────────────────────────────────────────────────────

function Format-Size([long]$mb) {
    if ($mb -ge 1024) { return "$([math]::Round($mb / 1024.0, 1)) GB" }
    return "$mb MB"
}

function Get-HfUrl([string]$repo, [string]$file) {
    return "https://huggingface.co/$repo/resolve/main/$file`?download=true"
}

function Invoke-DownloadWithProgress {
    param(
        [string]$Url,
        [string]$Destination,
        [string]$Label
    )

    $tmpPath = "$Destination.tmp"
    $wc      = [System.Net.WebClient]::new()
    $wc.Headers.Add('User-Agent', 'Markirator-Installer/1.0')

    $state = [hashtable]::Synchronized(@{ Pct = 0; Status = 'Starting...' })

    $eventJob = Register-ObjectEvent -InputObject $wc -EventName DownloadProgressChanged `
                    -MessageData $state -Action {
                        $h    = $Event.MessageData
                        $e    = $Event.SourceEventArgs
                        $read = [math]::Round($e.BytesReceived       / 1MB, 1)
                        $tot  = [math]::Round($e.TotalBytesToReceive / 1MB, 1)
                        $h.Pct    = $e.ProgressPercentage
                        $h.Status = if ($e.TotalBytesToReceive -gt 0) {
                            "$read MB / $tot MB"
                        } else {
                            "$read MB"
                        }
                    }

    try {
        $task = $wc.DownloadFileTaskAsync($Url, $tmpPath)

        while (-not $task.IsCompleted) {
            Write-Progress -Activity $Label -Status $state.Status -PercentComplete $state.Pct
            Start-Sleep -Milliseconds 250
        }

        Write-Progress -Activity $Label -Completed

        if ($task.IsFaulted) {
            throw $task.Exception.GetBaseException()
        }

        Move-Item -Path $tmpPath -Destination $Destination -Force
        Write-Host "  [OK] $Label" -ForegroundColor Green

    } catch {
        if (Test-Path $tmpPath) { Remove-Item $tmpPath -Force -ErrorAction SilentlyContinue }
        throw
    } finally {
        Unregister-Event -SourceIdentifier $eventJob.Name -ErrorAction SilentlyContinue
        Remove-Job -Job $eventJob -Force -ErrorAction SilentlyContinue
        $wc.Dispose()
    }
}

function Update-AppSettingsWD {
    param(
        [string]$Path,
        [string]$ModelRelPath,
        [string]$TagsRelPath
    )

    $json = Get-Content $Path -Raw | ConvertFrom-Json
    $json.AutoTag.ModelPath = $ModelRelPath
    $json.AutoTag.TagsPath  = $TagsRelPath

    $text = $json | ConvertTo-Json -Depth 10
    [System.IO.File]::WriteAllText($Path, $text, [System.Text.UTF8Encoding]::new($false))
    Write-Host '  [OK] appsettings.json updated (AutoTag)' -ForegroundColor Green
}

function Update-AppSettingsYolo {
    param(
        [string]$Path,
        [string]$ModelRelPath,
        [string]$Mode
    )

    $json = Get-Content $Path -Raw | ConvertFrom-Json
    $json.YoloTag.ModelPath = $ModelRelPath
    $json.YoloTag.Mode      = $Mode

    $text = $json | ConvertTo-Json -Depth 10
    [System.IO.File]::WriteAllText($Path, $text, [System.Text.UTF8Encoding]::new($false))
    Write-Host '  [OK] appsettings.json updated (YoloTag)' -ForegroundColor Green
}

function Set-JsonProperty {
    param([object]$Target, [string]$Name, $Value)

    # ConvertFrom-Json does not allow assigning a missing property, and appsettings.json
    # from earlier versions does not yet contain the QdrantExePath key
    if ($Target.PSObject.Properties.Name -contains $Name) {
        $Target.$Name = $Value
    } else {
        $Target | Add-Member -NotePropertyName $Name -NotePropertyValue $Value
    }
}

function Update-AppSettingsQdrant {
    param(
        [string]$Path,
        [string]$ExeRelPath
    )

    $json = Get-Content $Path -Raw | ConvertFrom-Json

    if ($json.PSObject.Properties.Name -notcontains 'Llm') {
        $json | Add-Member -NotePropertyName 'Llm' -NotePropertyValue ([PSCustomObject]@{})
    }

    Set-JsonProperty -Target $json.Llm -Name 'QdrantExePath' -Value $ExeRelPath

    $text = $json | ConvertTo-Json -Depth 10
    [System.IO.File]::WriteAllText($Path, $text, [System.Text.UTF8Encoding]::new($false))
    Write-Host '  [OK] appsettings.json updated (Llm.QdrantExePath)' -ForegroundColor Green
}

function Select-FromList {
    param(
        [object[]]$Items,
        [string]$Prompt
    )

    # Returns the selected item, or $null when the user enters 0 (skip this step).
    while ($true) {
        $raw = Read-Host $Prompt
        $n   = 0
        if ([int]::TryParse($raw.Trim(), [ref]$n)) {
            if ($n -eq 0) { return $null }

            $selected = $Items | Where-Object { $_.Id -eq $n }
            if ($selected) { return $selected }
        }
        Write-Host "  Please enter a number from 1 to $($Items.Count), or 0 to skip." -ForegroundColor Yellow
    }
}

# ── YOLO CLI helpers ───────────────────────────────────────────────────────────

function Get-YoloCli {
    # Returns 'yolo' or 'python' depending on what's available, or $null when
    # ultralytics is missing — the YOLO step is then skipped, other steps still run.

    try {
        $ver = & yolo --version 2>&1
        if ($LASTEXITCODE -eq 0) {
            Write-Host "  Found: yolo $($ver -join ' '.Trim())" -ForegroundColor DarkGray
            return 'yolo'
        }
    } catch {}

    try {
        $ver = & python -c "import ultralytics; print(ultralytics.__version__)" 2>&1
        if ($LASTEXITCODE -eq 0) {
            Write-Host "  Found: ultralytics $($ver.Trim()) via python -m ultralytics" -ForegroundColor DarkGray
            return 'python'
        }
    } catch {}

    Write-Host ''
    Write-Host '  ultralytics is not installed or not on PATH — skipping YOLO models.' -ForegroundColor Yellow
    Write-Host '  Install it with:  pip install ultralytics' -ForegroundColor Yellow
    Write-Host '  Then run this installer again to add a YOLO model.' -ForegroundColor DarkGray
    return $null
}

function Invoke-YoloExport {
    param(
        [string]$ModelDir,
        [string]$PtName,
        [string]$YoloCmd   # 'yolo' or 'python'
    )

    $onnxName = [System.IO.Path]::ChangeExtension($PtName, '.onnx')
    $onnxPath = Join-Path $ModelDir $onnxName

    $null = New-Item -ItemType Directory -Force -Path $ModelDir

    Push-Location $ModelDir
    try {
        Write-Host "  Working dir : $ModelDir" -ForegroundColor DarkGray
        Write-Host "  Command     : yolo export model=$PtName format=onnx opset=17" -ForegroundColor Cyan
        Write-Host ''

        if ($YoloCmd -eq 'yolo') {
            & yolo export "model=$PtName" format=onnx opset=17 | Out-Host
        } else {
            & python -m ultralytics export "model=$PtName" format=onnx opset=17 | Out-Host
        }

        if ($LASTEXITCODE -ne 0) {
            throw "yolo export exited with code $LASTEXITCODE"
        }

        if (-not (Test-Path $onnxPath)) {
            throw "Export finished but '$onnxName' was not found in $ModelDir"
        }

        Write-Host ''
        Write-Host "  [OK] $onnxName" -ForegroundColor Green

        # Offer to clean up the .pt checkpoint (can be large)
        $ptPath = Join-Path $ModelDir $PtName
        if (Test-Path $ptPath) {
            $ptSize = [math]::Round((Get-Item $ptPath).Length / 1MB, 1)
            $answer = Read-Host "  Remove $PtName ($ptSize MB) to save space? [y/N]"
            if ($answer -match '^[Yy]') {
                Remove-Item $ptPath -Force
                Write-Host "  [OK] Removed $PtName" -ForegroundColor DarkGray
            }
        }

        return $onnxName

    } finally {
        Pop-Location
    }
}

# ── WD tagger flow ─────────────────────────────────────────────────────────────

function Install-WdModel {
    param([string]$AppSettingsPath, [bool]$AppSettingsFound)

    # Returns a short status line for the final summary.

    Write-Host ''
    Write-Host '  WD Tagger Models  (source: HuggingFace / SmilingWolf)' -ForegroundColor White
    Write-Host '  Anime / illustration tagger — booru-style tags.' -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '     #   Name                       Description                         Size'
    Write-Host '     --  -------------------------  ----------------------------------  -------'

    foreach ($m in $WdModels) {
        $id      = "[$($m.Id)]".PadRight(4)
        $display = $m.Display.PadRight(27)
        $note    = $m.Note.PadRight(36)
        $size    = Format-Size $m.SizeMB
        Write-Host "     $id $display $note $size"
    }

    Write-Host ''
    Write-Host '     [0]  Skip — do not install a WD tagger' -ForegroundColor DarkGray
    Write-Host ''
    $selected = Select-FromList -Items $WdModels -Prompt "  Select model number [1-$($WdModels.Count)], or 0 to skip"

    if (-not $selected) {
        Write-Host ''
        Write-Host '  Skipped.' -ForegroundColor Yellow
        return 'skipped'
    }

    Write-Host ''
    Write-Host "  Selected: $($selected.Display)  (~$(Format-Size $selected.SizeMB))" -ForegroundColor Cyan
    Write-Host ''

    $modelDir     = Join-Path $AppDir "models\$($selected.Name)"
    $onnxPath     = Join-Path $modelDir 'model.onnx'
    $tagsPath     = Join-Path $modelDir 'selected_tags.csv'
    $skipDownload = $false

    if ((Test-Path $onnxPath) -and (Test-Path $tagsPath)) {
        $answer = Read-Host '  Model files already exist. Re-download? [y/N]'
        if ($answer -notmatch '^[Yy]') {
            $skipDownload = $true
            Write-Host '  Skipping download, keeping existing files.' -ForegroundColor Yellow
        }
        Write-Host ''
    }

    if (-not $skipDownload) {
        $null = New-Item -ItemType Directory -Force -Path $modelDir

        Write-Host "  Destination: $modelDir"
        Write-Host ''

        try {
            Invoke-DownloadWithProgress `
                -Url         (Get-HfUrl $selected.Repo 'model.onnx') `
                -Destination $onnxPath `
                -Label       'model.onnx'

            Invoke-DownloadWithProgress `
                -Url         (Get-HfUrl $selected.Repo 'selected_tags.csv') `
                -Destination $tagsPath `
                -Label       'selected_tags.csv'
        } catch {
            Write-Host ''
            Write-Host "  ERROR: $_" -ForegroundColor Red
            Write-Host '  WD tagger was not installed.' -ForegroundColor Red
            return 'failed'
        }
    }

    if ($AppSettingsFound) {
        Write-Host ''
        $modelRel = "models\$($selected.Name)\model.onnx"
        $tagsRel  = "models\$($selected.Name)\selected_tags.csv"
        Update-AppSettingsWD -Path $AppSettingsPath -ModelRelPath $modelRel -TagsRelPath $tagsRel
    } else {
        Write-Host "  Set these paths in appsettings.json > AutoTag:" -ForegroundColor DarkGray
        Write-Host "    ModelPath: models\$($selected.Name)\model.onnx" -ForegroundColor DarkGray
        Write-Host "    TagsPath:  models\$($selected.Name)\selected_tags.csv" -ForegroundColor DarkGray
    }

    return $selected.Display
}

# ── YOLO model flow ────────────────────────────────────────────────────────────

function Install-YoloModel {
    param([string]$AppSettingsPath, [bool]$AppSettingsFound)

    # Returns a short status line for the final summary.

    # Verify ultralytics is available before showing the menu
    Write-Host ''
    Write-Host '  Checking for ultralytics...' -ForegroundColor DarkGray
    $yoloCmd = Get-YoloCli
    if (-not $yoloCmd) { return 'skipped (ultralytics missing)' }
    Write-Host ''

    Write-Host '  YOLO Models  (exported via "yolo export ... format=onnx opset=17")' -ForegroundColor White
    Write-Host '  Recommended: YOLO26 (latest)' -ForegroundColor DarkYellow
    Write-Host ''
    Write-Host '     #    Name                    Mode               Description                      Size'
    Write-Host '     ---  ----------------------  -----------------  -------------------------------  ------'

    foreach ($m in $YoloModels) {
        $id      = "[$($m.Id)]".PadRight(4)
        $display = $m.Display.PadRight(23)
        $mode    = $m.Mode.PadRight(17)
        $note    = $m.Note.PadRight(33)
        $size    = Format-Size $m.SizeMB
        $tag     = if ($m.Name -like 'yolo26*') { ' *' } else { '  ' }
        Write-Host "     $id $display  $mode  $note  ~$size$tag"
    }

    Write-Host ''
    Write-Host '  * YOLO26 — latest generation (recommended)' -ForegroundColor DarkYellow

    Write-Host ''
    Write-Host '  Classification — tags the overall scene (1 000 ImageNet classes).' -ForegroundColor DarkGray
    Write-Host '  Object Detection — tags individual objects found in the image (80 COCO classes).' -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '     [0]  Skip — do not install a YOLO model' -ForegroundColor DarkGray
    Write-Host ''

    $selected = Select-FromList -Items $YoloModels -Prompt "  Select model number [1-$($YoloModels.Count)], or 0 to skip"

    if (-not $selected) {
        Write-Host ''
        Write-Host '  Skipped.' -ForegroundColor Yellow
        return 'skipped'
    }

    Write-Host ''
    Write-Host "  Selected : $($selected.Display)  [~$(Format-Size $selected.SizeMB)]  [$($selected.Mode)]" -ForegroundColor Cyan
    Write-Host ''

    $modelDir = Join-Path $AppDir "models\yolo\$($selected.Name)"
    $onnxName = [System.IO.Path]::ChangeExtension($selected.PtName, '.onnx')
    $onnxPath = Join-Path $modelDir $onnxName
    $skipExport = $false

    if (Test-Path $onnxPath) {
        $answer = Read-Host '  ONNX file already exists. Re-export? [y/N]'
        if ($answer -notmatch '^[Yy]') {
            $skipExport = $true
            Write-Host '  Skipping export, keeping existing file.' -ForegroundColor Yellow
        }
        Write-Host ''
    }

    if (-not $skipExport) {
        try {
            $onnxName = Invoke-YoloExport -ModelDir $modelDir -PtName $selected.PtName -YoloCmd $yoloCmd
        } catch {
            Write-Host ''
            Write-Host "  ERROR: $_" -ForegroundColor Red
            Write-Host '  YOLO model was not installed.' -ForegroundColor Red
            return 'failed'
        }
    }

    if ($AppSettingsFound) {
        Write-Host ''
        $modelRel = "models\yolo\$($selected.Name)\$onnxName"
        Update-AppSettingsYolo -Path $AppSettingsPath -ModelRelPath $modelRel -Mode $selected.Mode
    } else {
        Write-Host "  Set these in appsettings.json > YoloTag:" -ForegroundColor DarkGray
        Write-Host "    ModelPath: models\yolo\$($selected.Name)\$onnxName" -ForegroundColor DarkGray
        Write-Host "    Mode:      $($selected.Mode)" -ForegroundColor DarkGray
    }

    return "$($selected.Display)  [$($selected.Mode)]"
}

# ── CLIP flow ──────────────────────────────────────────────────────────

function Install-ClipModel {
    param([string]$AppSettingsPath, [bool]$AppSettingsFound)

    Write-Host ''
    Write-Host '  CLIP ViT-B/32 - local image grouping (CPU, no LLM or Qdrant).' -ForegroundColor White
    Write-Host '  Source: Xenova/clip-vit-base-patch32 (OpenAI CLIP, MIT), ~335 MB.' -ForegroundColor DarkGray
    Write-Host '     [1] Install CLIP vision encoder'
    Write-Host '     [0] Skip' -ForegroundColor DarkGray
    $selected = Select-FromList -Items @([PSCustomObject]@{ Id = 1 }) -Prompt '  Select 1 to install, or 0 to skip'
    if (-not $selected) { return 'skipped' }

    # Pin a known self-contained FP32 vision encoder and verify the HuggingFace LFS SHA-256.
    $revision = '6b7c523703ae26e39be4b03774966f8571c7f523'
    $expectedHash = 'FD6E1402A588279D1723C7534D4BCBA5BC0B14B47DFAB0E46F8C47B8270D7D40'
    $modelDir = Join-Path $AppDir 'models\clip-vit-base-patch32'
    $modelPath = Join-Path $modelDir 'vision_model.onnx'
    try {
        $valid = (Test-Path $modelPath) -and ((Get-FileHash $modelPath -Algorithm SHA256).Hash -eq $expectedHash)
        if (-not $valid) {
            $null = New-Item -ItemType Directory -Force -Path $modelDir
            # Keep any existing model until the new download has passed verification.
            $downloadPath = "$modelPath.download"
            Invoke-DownloadWithProgress `
                -Url "https://huggingface.co/Xenova/clip-vit-base-patch32/resolve/$revision/onnx/vision_model.onnx?download=true" `
                -Destination $downloadPath -Label 'CLIP vision_model.onnx'
            if ((Get-FileHash $downloadPath -Algorithm SHA256).Hash -ne $expectedHash) {
                Remove-Item -LiteralPath $downloadPath -Force
                throw 'CLIP checksum mismatch. The model was not installed.'
            }
            Move-Item -LiteralPath $downloadPath -Destination $modelPath -Force
        } else {
            Write-Host '  [OK] Existing CLIP model verified.' -ForegroundColor Green
        }

        if ($AppSettingsFound) {
            $json = Get-Content $AppSettingsPath -Raw | ConvertFrom-Json
            if ($json.PSObject.Properties.Name -notcontains 'ClipGrouping') {
                $json | Add-Member -NotePropertyName 'ClipGrouping' -NotePropertyValue ([PSCustomObject]@{})
            }
            Set-JsonProperty -Target $json.ClipGrouping -Name 'ModelPath' -Value 'models\clip-vit-base-patch32\vision_model.onnx'
            if ($json.ClipGrouping.PSObject.Properties.Name -notcontains 'GroupCount') {
                Set-JsonProperty -Target $json.ClipGrouping -Name 'GroupCount' -Value 10
            }
            if ($json.ClipGrouping.PSObject.Properties.Name -notcontains 'Automatic') {
                Set-JsonProperty -Target $json.ClipGrouping -Name 'Automatic' -Value $true
            }
            if ($json.ClipGrouping.PSObject.Properties.Name -notcontains 'MinimumGroupSize') {
                Set-JsonProperty -Target $json.ClipGrouping -Name 'MinimumGroupSize' -Value 5
            }
            [System.IO.File]::WriteAllText($AppSettingsPath, ($json | ConvertTo-Json -Depth 10),
                [System.Text.UTF8Encoding]::new($false))
            Write-Host '  [OK] appsettings.json updated (ClipGrouping)' -ForegroundColor Green
        } else {
            Write-Host "  Select this model in Group images (CLIP): $modelPath" -ForegroundColor DarkGray
        }
        return 'CLIP ViT-B/32'
    } catch {
        Write-Host "  CLIP installation failed: $_" -ForegroundColor Red
        return 'failed'
    }
}

# ── Qdrant flow ────────────────────────────────────────────────────────

function Get-QdrantRelease {
    # Use the latest GitHub release; if the API is unavailable (offline or rate-limited),
    # install a known existing version so the entire step does not fail.

    try {
        $release = Invoke-RestMethod -Uri $QdrantReleasesApi `
                       -Headers @{ 'User-Agent' = 'Markirator-Installer/1.0' }

        $asset = $release.assets | Where-Object { $_.name -eq $QdrantAsset } | Select-Object -First 1

        if ($asset) {
            return [PSCustomObject]@{ Tag = $release.tag_name; Url = $asset.browser_download_url }
        }

        Write-Host "  Release $($release.tag_name) has no $QdrantAsset — using $QdrantFallbackTag" -ForegroundColor Yellow

    } catch {
        Write-Host "  GitHub API is unavailable — using $QdrantFallbackTag" -ForegroundColor Yellow
    }

    return [PSCustomObject]@{
        Tag = $QdrantFallbackTag
        Url = "https://github.com/qdrant/qdrant/releases/download/$QdrantFallbackTag/$QdrantAsset"
    }
}

function Install-Qdrant {
    param([string]$AppSettingsPath, [bool]$AppSettingsFound)

    # Returns a short status line for the final summary.

    $qdrantDir  = Join-Path $AppDir 'qdrant'
    $exePath    = Join-Path $qdrantDir 'qdrant.exe'
    $configDir  = Join-Path $qdrantDir 'config'
    $configPath = Join-Path $configDir 'config.yaml'
    $exeRelPath = 'qdrant\qdrant.exe'

    Write-Host ''
    Write-Host '  Qdrant Vector Database  (source: GitHub / qdrant)' -ForegroundColor White
    Write-Host '  Stores description and face vectors — without it semantic search and face' -ForegroundColor DarkGray
    Write-Host '  search do not work. Runs locally, no Docker required.' -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '     #   Name                       Description                         Size'
    Write-Host '     --  -------------------------  ----------------------------------  -------'
    Write-Host "     [1] $('Qdrant server'.PadRight(25)) $('Local vector database'.PadRight(36))$(Format-Size $QdrantSizeMB)"
    Write-Host ''
    Write-Host '     [0]  Skip — do not install Qdrant' -ForegroundColor DarkGray
    Write-Host ''

    $selected = Select-FromList -Items @([PSCustomObject]@{ Id = 1 }) -Prompt '  Select 1 to install, or 0 to skip'

    if (-not $selected) {
        Write-Host ''
        Write-Host '  Skipped.' -ForegroundColor Yellow
        return 'skipped'
    }

    if (Test-Path $exePath) {
        Write-Host ''
        $answer = Read-Host '  Qdrant is already installed. Re-download? [y/N]'
        if ($answer -notmatch '^[Yy]') {
            Write-Host '  Keeping the existing installation.' -ForegroundColor Yellow

            if ($AppSettingsFound) {
                Write-Host ''
                Update-AppSettingsQdrant -Path $AppSettingsPath -ExeRelPath $exeRelPath
            }

            return 'already installed'
        }
    }

    Write-Host ''
    Write-Host '  Resolving the latest release...' -ForegroundColor DarkGray
    $release = Get-QdrantRelease

    Write-Host ''
    Write-Host "  Version    : $($release.Tag)" -ForegroundColor Cyan
    Write-Host "  Destination: $qdrantDir"
    Write-Host ''

    $zipPath = Join-Path ([System.IO.Path]::GetTempPath()) $QdrantAsset

    try {
        Invoke-DownloadWithProgress `
            -Url         $release.Url `
            -Destination $zipPath `
            -Label       $QdrantAsset

        $null = New-Item -ItemType Directory -Force -Path $qdrantDir
        Expand-Archive -Path $zipPath -DestinationPath $qdrantDir -Force
        Remove-Item $zipPath -Force -ErrorAction SilentlyContinue

        if (-not (Test-Path $exePath)) {
            throw "qdrant.exe was not found inside $QdrantAsset"
        }

        Write-Host '  [OK] qdrant.exe' -ForegroundColor Green

    } catch {
        Write-Host ''
        Write-Host "  ERROR: $_" -ForegroundColor Red
        Write-Host '  Qdrant was not installed.' -ForegroundColor Red
        return 'failed'
    }

    # The server works without config\config.yaml: defaults are embedded in the executable, and the archive lacks this file.
    # Place it alongside the executable for editing, but do not fail the step if the download fails.
    try {
        $null = New-Item -ItemType Directory -Force -Path $configDir
        Invoke-DownloadWithProgress `
            -Url         ($QdrantConfigUrl -f $release.Tag) `
            -Destination $configPath `
            -Label       'config.yaml'
    } catch {
        Write-Host "  Could not download config.yaml — the server will run on built-in defaults." -ForegroundColor Yellow
    }

    if ($AppSettingsFound) {
        Write-Host ''
        Update-AppSettingsQdrant -Path $AppSettingsPath -ExeRelPath $exeRelPath
    } else {
        Write-Host '  Set this path in appsettings.json > Llm:' -ForegroundColor DarkGray
        Write-Host "    QdrantExePath: $exeRelPath" -ForegroundColor DarkGray
    }

    Write-Host ''
    Write-Host '  Start the server from the LLM Describe dialog (START QDRANT button)' -ForegroundColor DarkGray
    Write-Host '  or by running qdrant.exe manually.' -ForegroundColor DarkGray

    return "Qdrant $($release.Tag)"
}

# ── Main ───────────────────────────────────────────────────────────────────────

Write-Host ''
Write-Host '  =============================================' -ForegroundColor Cyan
Write-Host '       Markirator  --  Model Installer         ' -ForegroundColor Cyan
Write-Host '  =============================================' -ForegroundColor Cyan
Write-Host ''

$appSettingsPath  = Join-Path $AppDir 'appsettings.json'
$appSettingsFound = Test-Path $appSettingsPath

if (-not $appSettingsFound) {
    Write-Host "  Note: appsettings.json not found in $AppDir" -ForegroundColor Yellow
    Write-Host '        Paths will not be updated automatically.' -ForegroundColor Yellow
    Write-Host ''
}

# Each model type is configured in turn; every step can be skipped with 0.
$steps = @(
    [PSCustomObject]@{ Title = 'WD Tagger'; Action = { Install-WdModel   -AppSettingsPath $appSettingsPath -AppSettingsFound $appSettingsFound } }
    [PSCustomObject]@{ Title = 'YOLO';      Action = { Install-YoloModel -AppSettingsPath $appSettingsPath -AppSettingsFound $appSettingsFound } }
    [PSCustomObject]@{ Title = 'CLIP';      Action = { Install-ClipModel -AppSettingsPath $appSettingsPath -AppSettingsFound $appSettingsFound } }
    [PSCustomObject]@{ Title = 'Qdrant';    Action = { Install-Qdrant    -AppSettingsPath $appSettingsPath -AppSettingsFound $appSettingsFound } }
)

Write-Host "  You will be asked what to install at each step ($($steps.Count) in total)." -ForegroundColor DarkGray
Write-Host '  Enter 0 at any step to skip it.' -ForegroundColor DarkGray
Write-Host ''

$results = [ordered]@{}
$stepNo  = 0

foreach ($step in $steps) {
    $stepNo++

    Write-Host ''
    Write-Host "  ---------------------------------------------" -ForegroundColor Cyan
    Write-Host "   Step $stepNo/$($steps.Count):  $($step.Title)" -ForegroundColor Cyan
    Write-Host "  ---------------------------------------------" -ForegroundColor Cyan

    $results[$step.Title] = & $step.Action
}

Write-Host ''
Write-Host '  =============================================' -ForegroundColor Green
Write-Host '  Done!' -ForegroundColor Green
Write-Host ''

foreach ($title in $results.Keys) {
    $value  = $results[$title]
    $colour = if ($value -eq 'failed')  { 'Red' }
              elseif ($value -like 'skipped*') { 'DarkGray' }
              else { 'Green' }
    Write-Host "    $($title.PadRight(12)) $value" -ForegroundColor $colour
}

Write-Host ''
if ($appSettingsFound) {
    Write-Host '  Markirator is configured and ready to use.' -ForegroundColor DarkGray
}
Write-Host '  =============================================' -ForegroundColor Green
Write-Host ''
Read-Host '  Press Enter to exit'
