# Build a multi-size .ico from assets\avatar.jpg  ->  assets\app.ico
# sizes <= 48 are stored as 32bpp DIB frames, >= 64 as PNG frames (standard Windows layout)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root "assets\avatar.jpg"
$out  = Join-Path $root "assets\app.ico"
if (-not (Test-Path $src)) { throw "missing $src" }
$sizes = @(16, 24, 32, 48, 64, 128, 256)

$img = [System.Drawing.Image]::FromFile($src)

function Resize-Square([System.Drawing.Image]$image, [int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $rect = New-Object System.Drawing.Rectangle 0, 0, $s, $s
    $g.DrawImage($image, $rect)
    $g.Dispose()
    return $bmp
}

function Get-DibBytes([System.Drawing.Bitmap]$bmp, [int]$s) {
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms
    # BITMAPINFOHEADER
    $bw.Write([int]40); $bw.Write([int]$s); $bw.Write([int]($s * 2))
    $bw.Write([int16]1); $bw.Write([int16]32); $bw.Write([int]0)
    $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0)
    $rect = New-Object System.Drawing.Rectangle 0, 0, $s, $s
    $d = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $stride = $d.Stride
    $line = New-Object byte[] ($s * 4)
    for ($y = $s - 1; $y -ge 0; $y--) {
        [System.Runtime.InteropServices.Marshal]::Copy([IntPtr]($d.Scan0.ToInt64() + [long]$y * $stride), $line, 0, $s * 4)
        $bw.Write($line, 0, $line.Length)
    }
    $bmp.UnlockBits($d)
    # AND mask (all opaque)
    $maskLen = [int]([math]::Floor(($s + 31) / 32) * 4)
    $mask = New-Object byte[] $maskLen
    for ($y = 0; $y -lt $s; $y++) { $bw.Write($mask, 0, $maskLen) }
    $bw.Flush()
    return $ms.ToArray()
}

$frames = New-Object System.Collections.ArrayList
foreach ($s in $sizes) {
    $bmp = Resize-Square $img $s
    if ($s -ge 64) {
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        [void]$frames.Add(@($s, $ms.ToArray()))
        $ms.Dispose()
    } else {
        [void]$frames.Add(@($s, (Get-DibBytes $bmp $s)))
    }
    $bmp.Dispose()
}
$img.Dispose()

$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([int16]0); $bw.Write([int16]1); $bw.Write([int16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $dim = 0
    if ([int]$f[0] -lt 256) { $dim = [int]$f[0] }
    $bytes = [byte[]]$f[1]
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([int16]1); $bw.Write([int16]32)
    $bw.Write([int]$bytes.Length); $bw.Write([int]$offset)
    $offset += $bytes.Length
}
foreach ($f in $frames) {
    $bytes = [byte[]]$f[1]
    $bw.Write($bytes, 0, $bytes.Length)
}
$bw.Flush(); $bw.Dispose(); $fs.Dispose()

Write-Host ("icon written: {0} ({1} bytes, sizes: {2})" -f $out, (Get-Item $out).Length, ($sizes -join "/"))
