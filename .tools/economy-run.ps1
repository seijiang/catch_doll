# 从任意目录复跑隔离经济回归；不启动Unity，不接触真实PlayerPrefs。
# 2026-12-16 改版后（三形态/严格价格带/暴击整批加价/升级成本下调）旧 baseline 对照不再适用；
# 历史日志 economy-regression-final.txt / economy-baseline-regression-final.txt 保留为旧版证据。
# 当前回归写入 economy-regression-v2.txt；完整验证（含 catalog 一致性与配表网站）请运行 .tools/catalog-run.ps1。
param([int]$Seeds = 1000, [switch]$FullSimulation)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$OutputEncoding = [Text.Encoding]::UTF8
$project = Join-Path $PSScriptRoot 'economy-tests/Economy.csproj'
$finalLog = Join-Path $PSScriptRoot 'economy-regression-v2.txt'
dotnet run --project $project | Set-Content -Encoding utf8 $finalLog
if ($LASTEXITCODE -ne 0) { throw '新版经济回归失败。' }
Write-Output "经济回归通过；日志：$finalLog。此结果不代表Unity编译或实机验收。"
if ($FullSimulation) {
    if ($Seeds -lt 1) { throw 'Seeds必须大于零。' }
    $output = Join-Path $PSScriptRoot 'economy-v2-1800.json'
    dotnet run --project $project -- sim $Seeds 1800 batches | Set-Content -Encoding utf8 $output
    if ($LASTEXITCODE -ne 0) { throw '新版1800只模拟失败。' }
    Write-Output "已写入旧经验吞吐模型模拟（非验收口径）：$output"
}
