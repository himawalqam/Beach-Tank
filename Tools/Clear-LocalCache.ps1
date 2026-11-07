[CmdletBinding()]
param([switch]$Apply)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$temp = Join-Path $root '.utmp'
$testApks = @(
    'ad-400-diagnostics/final-verification.apk'
    'ad-400-diagnostics/review-verification.apk'
    'ad-developer-build-20261004/developer-verification.apk'
    'ad-developer-build-20261004/final-verification.apk'
    'animation-export/animation-verification.apk'
    'anime-rebuild/verify.apk'
    'chapter-operations/previous.apk'
    'chapter-operations/verify.apk'
    'gun-aim/gun-verification.apk'
    'immediate-fire-build/previous.apk'
    'immediate-fire-build/verify.apk'
    'mobile-release/coastal-verify.apk'
    'operations-v2/previous.apk'
    'operations-v2/verify.apk'
    'tapadn-demo-compare/diagnostic.apk'
    'tapadn-integration/current-apk-metadata.apk'
    'user-models/verify.apk'
)

$customStorage = git -C $root config --get lfs.storage
if ($LASTEXITCODE -gt 1) { throw 'Unable to read the Git LFS configuration.' }
if ($customStorage) { throw 'Custom LFS storage configured. Check whether it is shared before pruning.' }

if (Test-Path -LiteralPath $temp -PathType Container) {
    if ((Get-Item -LiteralPath $temp -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'The .utmp folder points outside the checkout.'
    }
    foreach ($relative in $testApks) {
        $path = Join-Path $temp $relative
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
        $file = Get-Item -LiteralPath $path -Force
        if (($file.Attributes -bor $file.Directory.Attributes) -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing to traverse a linked path: $path"
        }
        git -C $root check-ignore --quiet -- ".utmp/$relative"
        if ($LASTEXITCODE -ne 0) { throw "APK is not ignored by Git: $path" }
        if ($Apply) {
            Remove-Item -LiteralPath $file.FullName
            Write-Output ("Removed: {0} ({1:N1} MiB)" -f $relative, ($file.Length / 1MB))
        } else {
            Write-Output ("Would remove: {0} ({1:N1} MiB)" -f $relative, ($file.Length / 1MB))
        }
    }
}

if ($Apply) {
    git -C $root lfs prune --verify-remote --verify-unreachable --when-unverified=continue
} else {
    Write-Output 'The dry run estimates LFS candidates before checking remote availability.'
    git -C $root lfs prune --dry-run
}
if ($LASTEXITCODE -ne 0) { throw 'Git LFS prune failed. Check the Git LFS version and remote access.' }
