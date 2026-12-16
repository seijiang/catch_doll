# 数据层 / catalog.json / 配表网站验证入口（不启动 Unity；浏览器验证需要本机 Chrome/Edge 与 puppeteer）
param([switch]$SkipBrowser)
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $PSScriptRoot 'economy-tests/Economy.csproj'
$evidence = Join-Path $PSScriptRoot 'catalog-editor-evidence'
New-Item -ItemType Directory -Force -Path $evidence | Out-Null
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$OutputEncoding = [Text.Encoding]::UTF8
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$failed = $false

Write-Output '[1/6] 构建 .NET 纯逻辑测试'
& dotnet build $project -v q --nologo | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'dotnet build 失败' }

Write-Output '[2/6] C# 回归（CollectibleDatabase / GameStore）'
$log = & dotnet run --project $project --no-build 2>&1 | ForEach-Object { "$_" }
$code = $LASTEXITCODE
$log | Set-Content -Encoding utf8 (Join-Path $PSScriptRoot 'economy-regression-v2.txt')
$log | Set-Content -Encoding utf8 (Join-Path $evidence 'economy-regression.txt')
$log | Select-Object -Last 3 | ForEach-Object { Write-Output $_ }
if ($code -ne 0) { $failed = $true }

Write-Output '[3/6] catalog.json 与代码默认目录一致性 + 运行时加载/回退证明'
$proofLog = New-Object System.Collections.Generic.List[string]
foreach ($mode in @('check-defaults','proof-load','proof-fallback','proof-malformed')) {
    $out = & dotnet run --project $project --no-build -- $mode 2>&1 | ForEach-Object { "$_" }
    $c = $LASTEXITCODE
    $proofLog.Add("=== $mode (exit=$c) ===")
    foreach ($line in $out) { $proofLog.Add($line) }
    if ($c -ne 0) { $failed = $true }
}
$proofLog | Set-Content -Encoding utf8 (Join-Path $evidence 'catalog-runtime-proofs.txt')
$proofLog | Where-Object { $_ -match '^(===|通过|失败)' } | ForEach-Object { Write-Output $_ }

Write-Output '[4/6] 导出 C# 经济数值 JSON'
$eco = & dotnet run --project $project --no-build -- economy 2>$null | ForEach-Object { "$_" }
if ($LASTEXITCODE -ne 0) { $failed = $true; throw '导出 C# 经济数值失败' }
$eco | Set-Content -Encoding utf8 (Join-Path $evidence 'csharp-economy.json')

Write-Output '[5/6] 网站纯逻辑验证（Node，与 C# 交叉比对）'
$logicLog = & node (Join-Path $root 'tools/catalog-editor/verify-logic.cjs') --csharp (Join-Path $evidence 'csharp-economy.json') 2>&1 | ForEach-Object { "$_" }
$logicCode = $LASTEXITCODE
$logicLog | Set-Content -Encoding utf8 (Join-Path $evidence 'logic-verify.txt')
$logicLog | Select-Object -Last 2 | ForEach-Object { Write-Output $_ }
if ($logicCode -ne 0) { $failed = $true }

if (-not $SkipBrowser) {
    Write-Output '[6/6] 无头浏览器验证（临时副本，不改工程 catalog.json）'
    $browserLog = & node (Join-Path $root 'tools/catalog-editor/verify-browser.cjs') 2>&1 | ForEach-Object { "$_" }
    $browserCode = $LASTEXITCODE
    $browserLog | Set-Content -Encoding utf8 (Join-Path $evidence 'browser-verify-log.txt')
    $browserLog | Select-Object -Last 2 | ForEach-Object { Write-Output $_ }
    if ($browserCode -ne 0) { $failed = $true }
} else {
    Write-Output '[6/6] 跳过浏览器验证（-SkipBrowser）'
}

if ($failed) { throw '数据/配表验证存在失败项，详见 .tools/catalog-editor-evidence/' }
Write-Output '全部数据/配表验证通过（结果不代表 Unity 编译、Play 或实机验收）。'
