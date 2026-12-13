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
[CatchDollWindowNative]::SetForegroundWindow($handle) | Out-Null
[CatchDollWindowNative]::DwmFlush() | Out-Null
if([CatchDollWindowNative]::GetForegroundWindow() -ne $handle){throw '游戏未获得前台，拒绝把其他窗口当成游戏截图。'}
$rect=New-Object CatchDollWindowNative+RECT
$point=New-Object CatchDollWindowNative+POINT
[CatchDollWindowNative]::GetClientRect($handle,[ref]$rect) | Out-Null
[CatchDollWindowNative]::ClientToScreen($handle,[ref]$point) | Out-Null
$width=$rect.right-$rect.left;$height=$rect.bottom-$rect.top
$bitmap=New-Object System.Drawing.Bitmap($width,$height)
$graphics=[System.Drawing.Graphics]::FromImage($bitmap)
try {
 $graphics.CopyFromScreen($point.x,$point.y,0,0,$bitmap.Size)
 $path=Join-Path (Get-Location) 'docs\reports\windows-player-startup.png'
 $bitmap.Save($path,[System.Drawing.Imaging.ImageFormat]::Png)
 $samples=0;$pink=0;$nonBlack=0
 for($y=0;$y -lt $height;$y+=5){for($x=0;$x -lt $width;$x+=5){$color=$bitmap.GetPixel($x,$y);$samples++;if($color.R -gt 240 -and $color.B -gt 240 -and $color.G -lt 30){$pink++};if([int]$color.R+[int]$color.G+[int]$color.B -gt 30){$nonBlack++}}}
 $text="独立进程=$playerId`n窗口标题=$($process.MainWindowTitle)`n客户区=${width}x${height}`n响应=$($process.Responding)`n工作集MB=$([Math]::Round($process.WorkingSet64/1MB,1))`n抽样非黑比例=$([Math]::Round($nonBlack/[double]$samples,4))`n错误着色器近似洋红比例=$([Math]::Round($pink/[double]$samples,6))`n截图=$path`n注意：像素检查只作黑屏/错误着色器初筛，不是人工或模型审美验收。"
 $text | Set-Content -Encoding utf8 'docs\reports\windows-runtime-check.txt'
 Write-Output $text
} finally {$graphics.Dispose();$bitmap.Dispose()}
