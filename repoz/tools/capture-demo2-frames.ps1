Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class Win32Demo {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
}
"@

$demo = Get-ChildItem 'C:\Users\Admin\Downloads' -Directory |
    ForEach-Object { Join-Path $_.FullName 'demo2.exe' } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
$dir = Split-Path -Parent $demo
$outDir = 'C:\Users\Admin\photos_deepseek\repoz\.cache\demo2'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$p = Start-Process -FilePath $demo -WorkingDirectory $dir -PassThru
Start-Sleep -Seconds 3

$h = $p.MainWindowHandle
[Win32Demo]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Milliseconds 500

$rect = New-Object Win32Demo+RECT
[Win32Demo]::GetWindowRect($h, [ref]$rect) | Out-Null
Write-Output "window: $($rect.Left),$($rect.Top) - $($rect.Right),$($rect.Bottom)"

$width = $rect.Right - $rect.Left
$height = $rect.Bottom - $rect.Top

function Save-Frame([string]$path) {
    $bmp = New-Object System.Drawing.Bitmap $width, $height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($rect.Left, $rect.Top, 0, 0, (New-Object System.Drawing.Size $width, $height))
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
}

Save-Frame (Join-Path $outDir 'frame-00.png')

# Click the "Run" button: center at 46.7% width, 96% height of the window.
$x = $rect.Left + [int]($width * 0.395)
$y = $rect.Top + [int]($height * 0.948)
[Win32Demo]::SetCursorPos($x, $y) | Out-Null
Start-Sleep -Milliseconds 200
[Win32Demo]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
[Win32Demo]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)

for ($i = 1; $i -le 10; $i++) {
    Start-Sleep -Milliseconds 350
    Save-Frame (Join-Path $outDir ("frame-{0:D2}.png" -f $i))
}

$p.Kill()
Write-Output "frames saved to $outDir"

