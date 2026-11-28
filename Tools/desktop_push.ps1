# Pushes the current branch through GitHub Desktop (git on the command line has no saved login).
# Usage: Tools\desktop_push.ps1 -Send   (without -Send it only brings the window forward and takes a screenshot)
param([switch]$Send)
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public class W { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
[DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
[DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
[DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
[DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e); }
"@
$p = Get-Process GitHubDesktop -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $p) {
  $exe = Get-ChildItem "$env:LOCALAPPDATA\GitHubDesktop\GitHubDesktop.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
  Start-Process $exe.FullName; Start-Sleep 8
  $p = Get-Process GitHubDesktop | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
}
$h = $p.MainWindowHandle
# Windows often refuses to hand the foreground over; joining the current foreground thread's input and an Alt tap get around it.
$front = $false
for ($try = 0; $try -lt 3 -and -not $front; $try++) {
  $t1 = [W]::GetWindowThreadProcessId([W]::GetForegroundWindow(), [IntPtr]::Zero); $t2 = [W]::GetCurrentThreadId()
  [W]::AttachThreadInput($t2, $t1, $true) | Out-Null
  [W]::keybd_event(0x12,0,0,[UIntPtr]::Zero); [W]::keybd_event(0x12,0,2,[UIntPtr]::Zero)
  [W]::ShowWindow($h, 6) | Out-Null; [W]::ShowWindow($h, 9) | Out-Null; [W]::ShowWindow($h, 3) | Out-Null
  [W]::BringWindowToTop($h) | Out-Null
  [W]::SetForegroundWindow($h) | Out-Null
  [W]::AttachThreadInput($t2, $t1, $false) | Out-Null
  Start-Sleep 2
  # Only press Ctrl+P if GitHub Desktop really is in front: in Unity, Ctrl+P toggles Play mode.
  $front = [W]::GetForegroundWindow() -eq $h
}
"GitHub Desktop in front: $front"
# The Alt tap above can leave Alt held down; then Ctrl+P arrives as Ctrl+Alt+P, which opens GitHub Desktop's pull request
# preview instead of pushing (seen 2026-11-28). Release Alt (both sides), Ctrl and Shift before pressing anything.
foreach ($k in 0x12, 0xA4, 0xA5, 0x11, 0x10) { [W]::keybd_event([byte]$k, 0, 2, [UIntPtr]::Zero) }
Start-Sleep -Milliseconds 200
if ($Send -and $front) { [System.Windows.Forms.SendKeys]::SendWait("^p"); Start-Sleep 8 }
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
$out = Join-Path $PSScriptRoot "..\.livebridge\desktop.png"
$small = New-Object System.Drawing.Bitmap $bmp, ([int]($b.Width/2)), ([int]($b.Height/2))
$small.Save($out); "saved $out"

