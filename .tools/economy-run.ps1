# 从任意目录复跑隔离经济回归；不启动Unity，不接触真实PlayerPrefs。
param([int]$Seeds = 1000, [switch]$FullSimulation)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'economy-tests/Economy.csproj'
$baselineLog = Join-Path $PSScriptRoot 'economy-baseline-regression-final.txt'
$finalLog = Join-Path $PSScriptRoot 'economy-regression-final.txt'
dotnet run --project $project -p:EconomySource=../economy-baseline | Set-Content -Encoding utf8 $baselineLog
if ($LASTEXITCODE -ne 1) { throw '旧版没有产生预期回归失败，请检查运行器。' }
dotnet run --project $project | Set-Content -Encoding utf8 $finalLog
if ($LASTEXITCODE -ne 0) { throw '新版经济回归失败。' }
Write-Output "经济回归通过；日志：$finalLog。此结果不代表Unity编译或实机验收。"
if ($FullSimulation) {
    if ($Seeds -lt 1) { throw 'Seeds必须大于零。' }
    $output = Join-Path $PSScriptRoot 'economy-final-1800.json'
    dotnet run --project $project -- sim $Seeds 1800 batches | Set-Content -Encoding utf8 $output
    if ($LASTEXITCODE -ne 0) { throw '新版1800只模拟失败。' }
    $env:PYTHONIOENCODING = 'utf-8'
    python (Join-Path $PSScriptRoot 'economy-summary.py') $output
    if ($LASTEXITCODE -ne 0) { throw '统计汇总失败。' }
}
