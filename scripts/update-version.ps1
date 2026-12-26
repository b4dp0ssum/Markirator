$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Invoke-Git {
    param([string[]]$Arguments)

    $output = & git @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "git $($Arguments -join ' ') failed (exit code $LASTEXITCODE)."
    }

    return ($output -join "`n")
}

function Get-Version {
    param([string]$Content)

    $matches = [regex]::Matches($Content, '<Version>([0-9]+)\.([0-9]+)\.([0-9]+)</Version>')
    if ($matches.Count -ne 1) {
        throw "Directory.Build.props must contain exactly one numeric <Version>major.minor.patch</Version>."
    }

    $match = $matches[0]
    $version = [version]::new(
        [int]$match.Groups[1].Value,
        [int]$match.Groups[2].Value,
        [int]$match.Groups[3].Value)
    if ($version.Major -gt 65534 -or $version.Minor -gt 65534 -or $version.Build -gt 65534) {
        throw "Version components must not exceed 65534 (.NET assembly version limit)."
    }

    return $version
}

try {
    $root = Invoke-Git -Arguments @("rev-parse", "--show-toplevel")
    Set-Location -LiteralPath $root

    $branch = & git symbolic-ref --quiet --short HEAD
    if ($LASTEXITCODE -eq 1) {
        exit 0
    }
    if ($LASTEXITCODE -ne 0) {
        throw "Cannot determine the current branch."
    }
    if ($branch -cnotin @("develop", "release")) {
        exit 0
    }

    # --only/pathspec commits use a temporary index, while Git later installs a
    # separately prepared real index. Adding the version only to the temporary
    # one would leave a staged version rollback after the commit.
    if ($env:GIT_INDEX_FILE -and (Split-Path -Leaf $env:GIT_INDEX_FILE) -like "next-index-*") {
        throw "Path-only commits are not supported by versioning. Stage the intended files and run git commit without --only or path arguments."
    }

    $mergeHeadPath = Invoke-Git -Arguments @("rev-parse", "--git-path", "MERGE_HEAD")
    $isMerge = Test-Path -LiteralPath $mergeHeadPath
    & git diff --cached --quiet --exit-code
    if ($LASTEXITCODE -eq 0 -and -not $isMerge) {
        # Do not turn an otherwise empty commit into a version-only commit.
        exit 0
    }
    if ($LASTEXITCODE -notin @(0, 1)) {
        throw "Cannot inspect staged changes."
    }

    & git diff --quiet --exit-code -- Directory.Build.props
    if ($LASTEXITCODE -ne 0) {
        throw "Directory.Build.props has unstaged changes. Stage or save them before committing."
    }

    $content = Invoke-Git -Arguments @("show", ":Directory.Build.props")
    $stagedVersion = Get-Version -Content $content

    # Use committed parent versions, not a previous hook attempt left in the index.
    # The fallback matches the original .NET default before versioning was introduced.
    $parentVersions = @([version]"1.0.0")
    $parents = @()
    & git rev-parse --verify --quiet HEAD | Out-Null
    if ($LASTEXITCODE -eq 0) {
        $parents += "HEAD"
    }
    if (Test-Path -LiteralPath $mergeHeadPath) {
        $parents += Get-Content -LiteralPath $mergeHeadPath
    }

    foreach ($parent in $parents) {
        $versionFile = Invoke-Git -Arguments @("ls-tree", "--name-only", $parent, "--", "Directory.Build.props")
        if ($versionFile) {
            $versionPath = "${parent}:Directory.Build.props"
            $parentContent = Invoke-Git -Arguments @("show", $versionPath)
            $parentVersions += Get-Version -Content $parentContent
        }
    }

    $baseVersion = $parentVersions | Sort-Object -Descending | Select-Object -First 1
    if ($branch -ceq "develop") {
        $nextVersion = [version]::new($baseVersion.Major, ($baseVersion.Minor + 1), 0)
    } else {
        $nextVersion = [version]::new(($baseVersion.Major + 1), 0, 0)
    }
    if ($nextVersion.Major -gt 65534 -or $nextVersion.Minor -gt 65534) {
        throw "Incrementing the version would exceed the .NET assembly version limit (65534)."
    }

    if ($stagedVersion -ne $nextVersion -and $stagedVersion -notin $parentVersions) {
        throw "Unexpected staged version $stagedVersion. Use a parent version ($($parentVersions -join ', ')) or the expected version $nextVersion."
    }

    if ($stagedVersion -eq $nextVersion) {
        Write-Host "Version already prepared: $nextVersion ($branch)."
        exit 0
    }

    $path = Join-Path $root "Directory.Build.props"
    $originalContent = [System.IO.File]::ReadAllText($path)
    $updatedContent = [regex]::Replace(
        $originalContent,
        '<Version>[0-9]+\.[0-9]+\.[0-9]+</Version>',
        "<Version>$nextVersion</Version>")
    [System.IO.File]::WriteAllText($path, $updatedContent, [System.Text.UTF8Encoding]::new($false))
    Invoke-Git -Arguments @("add", "--", "Directory.Build.props") | Out-Null

    Write-Host "Version: $baseVersion -> $nextVersion ($branch)."
} catch {
    [Console]::Error.WriteLine("Version hook: $($_.Exception.Message)")
    exit 1
}
