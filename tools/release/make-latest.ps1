param(
    [string]$VersionedZip = '',
    [switch]$KeepExistingVersioned
)

# 打包收尾固定步骤：把本次版本包复制/校验成 PlushReserve-latest-Windows.zip。
# 用法（在仓库根目录）：
#   pwsh -NoProfile -File tools/release/make-latest.ps1 -VersionedZip Builds/PlushReserve-v0.2.21-Windows-20261227.zip
# 不传 -VersionedZip 时自动取 Builds 下最新的 PlushReserve-v*-Windows-*.zip（排除 latest 自身）。
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$builds = Join-Path $root 'Builds'
if (-not (Test-Path -LiteralPath $builds)) { throw "找不到 Builds 目录：$builds" }

if ([string]::IsNullOrWhiteSpace($VersionedZip)) {
    $cand = Get-ChildItem -LiteralPath $builds -Filter 'PlushReserve-v*-Windows-*.zip' -File |
        Where-Object { $_.Name -notlike '*latest*' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($null -eq $cand) { throw 'Builds 下没有找到 PlushReserve-v*-Windows-*.zip，请先生成版本包。' }
    $VersionedZip = $cand.FullName
} elseif (-not [System.IO.Path]::IsPathRooted($VersionedZip)) {
    $VersionedZip = Join-Path $root $VersionedZip
}
if (-not (Test-Path -LiteralPath $VersionedZip -PathType Leaf)) { throw "找不到版本包：$VersionedZip" }
$VersionedZip = (Resolve-Path -LiteralPath $VersionedZip).Path
if ([System.IO.Path]::GetFileName($VersionedZip) -like '*latest*') { throw '请传版本包（PlushReserve-v...），不要传 latest 自身。' }

$latest = Join-Path $builds 'PlushReserve-latest-Windows.zip'
Copy-Item -LiteralPath $VersionedZip -Destination $latest -Force

$h1 = (Get-FileHash -LiteralPath $VersionedZip -Algorithm SHA256).Hash.ToLowerInvariant()
$h2 = (Get-FileHash -LiteralPath $latest -Algorithm SHA256).Hash.ToLowerInvariant()
if ($h1 -ne $h2) { throw "latest 包哈希不一致：$h1 vs $h2" }
$len = (Get-Item -LiteralPath $latest).Length
$entries = 0
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($latest)
try {
    $entries = $zip.Entries.Count
    $names = @($zip.Entries | ForEach-Object { $_.FullName })
    if ($names -notcontains 'PlushReserve.exe') { throw 'latest 包缺少 PlushReserve.exe' }
    if ($names -notcontains '使用说明.md') { throw 'latest 包缺少 使用说明.md' }
} finally { $zip.Dispose() }

[pscustomobject]@{
    Versioned = $VersionedZip
    Latest    = $latest
    Bytes     = $len
    Entries   = $entries
    SHA256    = $h2
} | Format-List
