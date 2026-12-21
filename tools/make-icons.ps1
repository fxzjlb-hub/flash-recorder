# Generates the two multiresolution icons embedded in FlashRecorder.exe.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$assets = Join-Path $root 'assets'

function New-IconBitmap([int]$size, [bool]$active) {
    $supersample = 4
    if ($size -ge 128) { $supersample = 2 }
    $n = $size * $supersample
    $bmp = New-Object Drawing.Bitmap($n, $n, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([Drawing.Color]::Transparent)

    function RoundRectPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
        $path = New-Object Drawing.Drawing2D.GraphicsPath
        $d = $r * 2
        $path.AddArc($x, $y, $d, $d, 180, 90)
        $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
        $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
        $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
        $path.CloseFigure()
        return $path
    }

    $inset = $n * 0.055
    $box = $n - 2 * $inset
    $radius = $n * 0.235
    $shape = RoundRectPath $inset $inset $box $box $radius
    $bg = New-Object Drawing.Drawing2D.LinearGradientBrush((New-Object Drawing.PointF($inset, $inset)), (New-Object Drawing.PointF(($n - $inset), ($n - $inset))), [Drawing.Color]::FromArgb(255,255,65,82), [Drawing.Color]::FromArgb(255,255,146,86))
    $g.FillPath($bg, $shape)
    $bg.Dispose()

    # Soft top highlight so the tile reads as glass rather than a flat swatch.
    $hiRect = New-Object Drawing.RectangleF($inset, $inset, $box, $box)
    $hi = New-Object Drawing.Drawing2D.LinearGradientBrush($hiRect, [Drawing.Color]::FromArgb(58,255,255,255), [Drawing.Color]::FromArgb(0,255,255,255), 90.0)
    $g.SetClip($shape)
    $hiPath = RoundRectPath $inset $inset $box ($box * 0.55) ($radius * 0.9)
    $g.FillPath($hi, $hiPath)
    $hi.Dispose(); $hiPath.Dispose(); $g.ResetClip()

    $cx = $n / 2.0; $cy = $n / 2.0
    if (-not $active) {
        # Outer translucent ring + solid record dot.
        $ringW = $n * 0.040
        $ringD = $n * 0.49
        $ringPen = New-Object Drawing.Pen([Drawing.Color]::FromArgb(150,255,255,255), $ringW)
        $g.DrawEllipse($ringPen, [single]($cx - $ringD / 2), [single]($cy - $ringD / 2), [single]$ringD, [single]$ringD)
        $ringPen.Dispose()
        $dotD = $n * 0.325
        $dotBrush = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(255,255,255,255))
        $g.FillEllipse($dotBrush, [single]($cx - $dotD / 2), [single]($cy - $dotD / 2), [single]$dotD, [single]$dotD)
        $dotBrush.Dispose()
    } else {
        # Active recording: white stop square inside a bright ring.
        $ringW = $n * 0.036
        $ringD = $n * 0.52
        $ringPen = New-Object Drawing.Pen([Drawing.Color]::FromArgb(230,255,255,255), $ringW)
        $g.DrawEllipse($ringPen, [single]($cx - $ringD / 2), [single]($cy - $ringD / 2), [single]$ringD, [single]$ringD)
        $ringPen.Dispose()
        $side = $n * 0.245
        $sqPath = RoundRectPath ($cx - $side / 2) ($cy - $side / 2) $side $side ($n * 0.045)
        $sqBrush = New-Object Drawing.SolidBrush([Drawing.Color]::White)
        $g.FillPath($sqBrush, $sqPath)
        $sqBrush.Dispose(); $sqPath.Dispose()
    }
    $g.Dispose(); $shape.Dispose()

    if ($supersample -ne 1) {
        $small = New-Object Drawing.Bitmap($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $sg = [Drawing.Graphics]::FromImage($small)
        $sg.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $sg.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $sg.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $sg.CompositingQuality = [Drawing.Drawing2D.CompositingQuality]::HighQuality
        $sg.Clear([Drawing.Color]::Transparent)
        $sg.DrawImage($bmp, 0, 0, $size, $size)
        $sg.Dispose(); $bmp.Dispose()
        return $small
    }
    return $bmp
}

function Write-Ico([string]$path, [bool]$active) {
    $sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
    $images = @()
    foreach ($s in $sizes) {
        $bmp = New-IconBitmap $s $active
        $ms = New-Object IO.MemoryStream
        $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
        $images += ,@($s, $ms.ToArray())
        $ms.Dispose(); $bmp.Dispose()
    }
    $fs = [IO.File]::Create($path)
    $bw = New-Object IO.BinaryWriter($fs)
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($img in $images) {
        $s = [int]$img[0]; $bytes = [byte[]]$img[1]
        $wb = if ($s -eq 256) { 0 } else { $s }
        $bw.Write([byte]$wb); $bw.Write([byte]$wb); $bw.Write([byte]0); $bw.Write([byte]0)
        $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$bytes.Length); $bw.Write([uint32]$offset)
        $offset += $bytes.Length
    }
    foreach ($img in $images) { $bw.Write([byte[]]$img[1]) }
    $bw.Flush(); $bw.Dispose(); $fs.Dispose()
    Write-Host ('wrote ' + $path + ' (' + (Get-Item $path).Length + ' bytes)')
}

Write-Ico (Join-Path $assets 'app.ico') $false
Write-Ico (Join-Path $assets 'app-rec.ico') $true
