Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$demo = Get-ChildItem 'C:\Users\Admin\Downloads' -Directory |
    ForEach-Object { Join-Path $_.FullName 'demo2.exe' } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1

if (-not $demo) { Write-Output 'demo2.exe not found'; exit 2 }

$dir = Split-Path -Parent $demo
$out = 'C:\Users\Admin\photos_deepseek\repoz\.cache\demo2-screen.png'

$p = Start-Process -FilePath $demo -WorkingDirectory $dir -PassThru
Start-Sleep -Seconds 4

$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()

Write-Output "captured $out"
Write-Output "alive=$(-not $p.HasExited)"
$p.Kill()
