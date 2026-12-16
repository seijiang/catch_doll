$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class CatchDollWindowNative {
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left,top,right,bottom; }
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x,y; }
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd,out RECT rect);
 [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hwnd,ref POINT point);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd,int command);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint flags);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
 [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
 [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
 [DllImport("dwmapi.dll")] public static extern int DwmFlush();
}
'@
[CatchDollWindowNative]::SetProcessDPIAware() | Out-Null
$playerId=[int](Get-Content -Raw '.tools\windows-player-pid.txt')
$process=Get-Process -Id $playerId
if($process.ProcessName -ne 'PlushReserve'){throw '进程身份与目标游戏不匹配。'}
$handle=$process.MainWindowHandle
if($handle -eq [IntPtr]::Zero){throw '目标游戏没有可用窗口。'}
[CatchDollWindowNative]::ShowWindow($handle,9) | Out-Null
# 尝试正常置于前台；若被 Windows 前台锁拦住，则用 PrintWindow 只抓目标窗口，绝不把别的窗口当游戏。
try { $ws=New-Object -ComObject WScript.Shell; [void]$ws.AppActivate($playerId); Start-Sleep -Milliseconds 400 } catch {}
$fgThread=[uint32]0
$fgHandle=[CatchDollWindowNative]::GetForegroundWindow()
$fgPid=[uint32]0
if($fgHandle -ne [IntPtr]::Zero){ $fgThread=[CatchDollWindowNative]::GetWindowThreadProcessId($fgHandle,[ref]$fgPid) }
$currentThread=[CatchDollWindowNative]::GetCurrentThreadId()
if($fgThread -ne 0){ [CatchDollWindowNative]::AttachThreadInput($currentThread,$fgThread,$true) | Out-Null }
[CatchDollWindowNative]::BringWindowToTop($handle) | Out-Null
[CatchDollWindowNative]::SetForegroundWindow($handle) | Out-Null
if($fgThread -ne 0){ [CatchDollWindowNative]::AttachThreadInput($currentThread,$fgThread,$false) | Out-Null }
[CatchDollWindowNative]::DwmFlush() | Out-Null
Start-Sleep -Milliseconds 500
$rect=New-Object CatchDollWindowNative+RECT
$point=New-Object CatchDollWindowNative+POINT
[CatchDollWindowNative]::GetClientRect($handle,[ref]$rect) | Out-Null
[CatchDollWindowNative]::ClientToScreen($handle,[ref]$point) | Out-Null
$width=$rect.right-$rect.left;$height=$rect.bottom-$rect.top
$bitmap=New-Object System.Drawing.Bitmap($width,$height)
$graphics=[System.Drawing.Graphics]::FromImage($bitmap)
$mode=''
try {
 $foreground=[CatchDollWindowNative]::GetForegroundWindow() -eq $handle
 if($foreground){
  $graphics.CopyFromScreen($point.x,$point.y,0,0,$bitmap.Size)
  $mode='前台窗口客户区屏幕抓取'
 } else {
  $hdc=$graphics.GetHdc()
  try { $ok=[CatchDollWindowNative]::PrintWindow($handle,$hdc,2) } finally { $graphics.ReleaseHdc($hdc) }
  if(-not $ok){throw 'PrintWindow失败'}
  $mode='PrintWindow(未取得前台时的目标窗口抓取)'
 }
 $path=Join-Path (Get-Location) 'docs\reports\windows-player-startup.png'
 $bitmap.Save($path,[System.Drawing.Imaging.ImageFormat]::Png)
 $samples=0;$pink=0;$nonBlack=0
 for($y=0;$y -lt $height;$y+=5){for($x=0;$x -lt $width;$x+=5){$color=$bitmap.GetPixel($x,$y);$samples++;if($color.R -gt 240 -and $color.B -gt 240 -and $color.G -lt 30){$pink++};if([int]$color.R+[int]$color.G+[int]$color.B -gt 30){$nonBlack++}}}
 $text="独立进程=$playerId`n窗口标题=$($process.MainWindowTitle)`n客户区=${width}x${height}`n响应=$($process.Responding)`n工作集MB=$([Math]::Round($process.WorkingSet64/1MB,1))`n抓取方式=$mode`n抽样非黑比例=$([Math]::Round($nonBlack/[double]$samples,4))`n错误着色器近似洋红比例=$([Math]::Round($pink/[double]$samples,6))`n截图=$path`n注意：像素检查只作黑屏/错误着色器初筛，不是人工或模型审美验收。"
 $text | Set-Content -Encoding utf8 'docs\reports\windows-runtime-check.txt'
 Write-Output $text
} finally {$graphics.Dispose();$bitmap.Dispose()}
