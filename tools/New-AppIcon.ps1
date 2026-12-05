<#
  New-AppIcon.ps1
  Zeichnet das App-Icon (Monitor mit zwei Wechselpfeilen) und schreibt eine ICO-Datei
  mit 16, 20, 24, 32, 40, 48, 64 und 256 px. Kleine Groessen als 32-Bit-DIB, 256 px als PNG.

  Aufruf (aus dem Repo-Root):
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\New-AppIcon.ps1
  Ausgabe:
    src\DisplaySwitcher\Assets\DisplaySwitcher.ico
    src\DisplaySwitcher\Assets\DisplaySwitcher-preview.png  (alle Groessen nebeneinander, nur zur Kontrolle)
#>
param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\src\DisplaySwitcher\Assets')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 256

function New-RoundedRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    $p
}

function New-Arrow([single[]]$pts) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $points = for ($i = 0; $i -lt $pts.Count; $i += 2) { New-Object System.Drawing.PointF($pts[$i], $pts[$i + 1]) }
    $p.AddPolygon([System.Drawing.PointF[]]$points)
    $p
}

# Zeichnet im 256er-Raster und skaliert auf $size.
function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.ScaleTransform($size / 256.0, $size / 256.0)

    $frame = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 38, 41, 46))
    $screenRect = New-Object System.Drawing.RectangleF(24, 34, 208, 142)
    $screen = New-Object System.Drawing.Drawing2D.LinearGradientBrush($screenRect,
        [System.Drawing.Color]::FromArgb(255, 40, 160, 255), [System.Drawing.Color]::FromArgb(255, 0, 90, 200), 90.0)
    $white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $accent = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 70, 85))

    # Heller Rand, damit der dunkle Rahmen auch auf dunkler Taskleiste sichtbar ist (mind. 1 px).
    $outline = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 200, 208, 218), [single][math]::Max(8, 256.0 / $size))
    $outline.LineJoin = 'Round'

    # Monitor: Fuss, Rahmen, Bildschirm
    $stand = New-RoundedRect 64 210 128 24 12
    $g.DrawPath($outline, $stand)
    $g.FillPath($frame, $stand)
    $g.FillRectangle($frame, 108, 186, 40, 28)
    $body = New-RoundedRect 8 20 240 170 20
    $g.DrawPath($outline, $body)
    $g.FillPath($frame, $body)
    $g.FillPath($screen, (New-RoundedRect 24 34 208 142 8))

    # Wechselpfeile: oben nach rechts (weiss), unten nach links (Akzentfarbe), mit Luft dazwischen
    $g.FillPath($white,  (New-Arrow @(50, 60,  152, 60,  152, 42,  206, 72,  152, 102, 152, 84,  50, 84)))
    $g.FillPath($accent, (New-Arrow @(206, 126, 104, 126, 104, 108, 50, 138, 104, 168, 104, 150, 206, 150)))

    $g.Dispose()
    $bmp
}

function Get-PngBytes([System.Drawing.Bitmap]$bmp) {
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $ms.ToArray()
}

# 32-Bit-DIB fuer ICO: BITMAPINFOHEADER (Hoehe doppelt), BGRA-Zeilen von unten, leere AND-Maske.
function Get-DibBytes([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width; $h = $bmp.Height
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    $maskStride = [int]([math]::Ceiling($w / 32.0) * 4)
    $bw.Write([int]40); $bw.Write([int]$w); $bw.Write([int]($h * 2))
    $bw.Write([int16]1); $bw.Write([int16]32); $bw.Write([int]0)
    $bw.Write([int]($w * $h * 4 + $maskStride * $h))
    $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0)

    $rect = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
    $data = $bmp.LockBits($rect, 'ReadOnly', [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $row = New-Object byte[] ($w * 4)
    for ($y = $h - 1; $y -ge 0; $y--) {
        [System.Runtime.InteropServices.Marshal]::Copy([IntPtr]($data.Scan0.ToInt64() + $y * $data.Stride), $row, 0, $w * 4)
        $bw.Write($row)
    }
    $bmp.UnlockBits($data)
    $bw.Write((New-Object byte[] ($maskStride * $h)))
    $bw.Flush()
    $ms.ToArray()
}

$images = foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $bytes = if ($s -ge 256) { Get-PngBytes $bmp } else { Get-DibBytes $bmp }
    [pscustomobject]@{ Size = $s; Bytes = $bytes; Bitmap = $bmp }
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$icoPath = Join-Path $OutDir 'DisplaySwitcher.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([int16]0); $bw.Write([int16]1); $bw.Write([int16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $dim = if ($img.Size -ge 256) { 0 } else { $img.Size }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([int16]1); $bw.Write([int16]32)
    $bw.Write([int]$img.Bytes.Length); $bw.Write([int]$offset)
    $offset += $img.Bytes.Length
}
foreach ($img in $images) { $bw.Write([byte[]]$img.Bytes) }
$bw.Close()

# Vorschau: alle Groessen nebeneinander auf hellem und dunklem Grund
[int]$totalW = ($sizes | Measure-Object -Sum).Sum + 10 * ($sizes.Count + 1)
$preview = New-Object System.Drawing.Bitmap($totalW, 552)
$pg = [System.Drawing.Graphics]::FromImage($preview)
$pg.FillRectangle([System.Drawing.Brushes]::WhiteSmoke, 0, 0, $totalW, 276)
$pg.FillRectangle((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 32, 32, 32))), 0, 276, $totalW, 276)
$x = 10
foreach ($img in $images) {
    $pg.DrawImageUnscaled($img.Bitmap, $x, 10)
    $pg.DrawImageUnscaled($img.Bitmap, $x, 286)
    $x += $img.Size + 10
}
$pg.Dispose()
$previewPath = Join-Path $OutDir 'DisplaySwitcher-preview.png'
$preview.Save($previewPath, [System.Drawing.Imaging.ImageFormat]::Png)

foreach ($img in $images) { $img.Bitmap.Dispose() }
Write-Host "Geschrieben: $icoPath"
Write-Host "Vorschau:    $previewPath"
