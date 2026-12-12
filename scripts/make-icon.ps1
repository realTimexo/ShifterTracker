# Builds src/ShiftTracker/app.ico (multi-size, PNG-compressed) from assets/icon.png.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$png = Join-Path $repo 'assets\icon.png'
$out = Join-Path $repo 'src\ShiftTracker\app.ico'
if (-not (Test-Path $png)) { Write-Host 'assets/icon.png not found - building without an exe icon.'; return }

$src = [System.Drawing.Image]::FromFile($png)
try {
    $images = @()
    foreach ($s in 16, 24, 32, 48, 64, 128, 256) {
        $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)
        $scale = [Math]::Min($s / $src.Width, $s / $src.Height)
        $w = $src.Width * $scale; $h = $src.Height * $scale
        $g.DrawImage($src, [single](($s - $w) / 2), [single](($s - $h) / 2), [single]$w, [single]$h)
        $g.Dispose()
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $images += , @{ Size = $s; Data = $ms.ToArray() }
        $ms.Dispose(); $bmp.Dispose()
    }

    $fs = [System.IO.File]::Create($out)
    $bw = New-Object System.IO.BinaryWriter $fs
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($i in $images) {
        $dim = if ($i.Size -ge 256) { 0 } else { $i.Size }
        $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
        $bw.Write([uint16]1); $bw.Write([uint16]32)
        $bw.Write([uint32]$i.Data.Length); $bw.Write([uint32]$offset)
        $offset += $i.Data.Length
    }
    foreach ($i in $images) { $bw.Write([byte[]]$i.Data) }
    $bw.Flush(); $bw.Dispose(); $fs.Dispose()
    Write-Host "Icon written: $out"
}
finally { $src.Dispose() }
