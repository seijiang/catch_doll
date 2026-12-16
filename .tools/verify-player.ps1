$ErrorActionPreference='Stop'
$exe=(Resolve-Path -LiteralPath 'Builds\Windows\PlushReserve.exe').Path
$log=Join-Path (Get-Location) 'docs\reports\windows-player-final.log'
$p=Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -ArgumentList @('-logFile',('"'+$log+'"'),'-screen-width','1600','-screen-height','900','-screen-fullscreen','0') -PassThru
$processHandle=$p.Handle # 退出后仍可可靠读取退出码，避免重新Get-Process丢失句柄。
$p.Id | Set-Content -Encoding ascii '.tools\windows-player-pid.txt'
try {
 if($p.WaitForExit(11000)){throw "独立程序在启动观察期内退出：$($p.ExitCode)"}
 & (Join-Path $PSScriptRoot 'capture-player.ps1')
} finally {
 if(-not $p.HasExited){
  if(-not $p.CloseMainWindow()){throw '无法请求目标游戏正常关闭。'}
  if(-not $p.WaitForExit(10000)){throw '目标游戏未在十秒内退出。'}
 }
}
$code=$p.ExitCode
"正常关闭并退出；退出码=$code" | Add-Content -Encoding utf8 'docs\reports\windows-runtime-check.txt'
if($code -ne 0){throw "独立程序退出码不是0：$code"}
Write-Output "最终独立Windows程序正常启动、截图、关闭，退出码=$code"
