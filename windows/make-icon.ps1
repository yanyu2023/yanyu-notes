Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

# Build a modern multi-size sticky-note icon: gradient rounded note, folded corner, text lines.
$out = Join-Path $PSScriptRoot 'app.ico'
$previewDir = Join-Path $env:TEMP 'sticky-note-icon-preview'
if (-not (Test-Path $previewDir)) {
    New-Item -ItemType Directory -Path $previewDir | Out-Null
}

function New-NoteBitmap([int]$size) {
    $ss = 4
    $R = [single]($size * $ss)

    $big = [System.Drawing.Bitmap]::new([int]$R, [int]$R)
    $g = [System.Drawing.Graphics]::FromImage($big)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $m = $R * 0.055
    $left = $m
    $top = $m
    $right = $R - $m
    $bottom = $R - $m
    $radius = $R * 0.215
    $d = $radius * 2
    $fold = $R * 0.265

    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc([single]($right - $d), [single]$top, [single]$d, [single]$d, -90, 90)
    $path.AddLine([single]$right, [single]($top + $radius), [single]$right, [single]($bottom - $fold))
    $path.AddLine([single]$right, [single]($bottom - $fold), [single]($right - $fold), [single]$bottom)
    $path.AddLine([single]($right - $fold), [single]$bottom, [single]($left + $radius), [single]$bottom)
    $path.AddArc([single]$left, [single]($bottom - $d), [single]$d, [single]$d, 90, 90)
    $path.AddLine([single]$left, [single]($bottom - $radius), [single]$left, [single]($top + $radius))
    $path.AddArc([single]$left, [single]$top, [single]$d, [single]$d, 180, 90)
    $path.CloseFigure()

    $rect = [System.Drawing.RectangleF]::new([single]$left, [single]$top, [single]($right - $left), [single]($bottom - $top))
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($rect, [System.Drawing.ColorTranslator]::FromHtml('#FFE895'), [System.Drawing.ColorTranslator]::FromHtml('#FFB22B'), [single]60)
    $blend = [System.Drawing.Drawing2D.ColorBlend]::new(3)
    $blend.Colors = [System.Drawing.Color[]]@(
        [System.Drawing.ColorTranslator]::FromHtml('#FFE895'),
        [System.Drawing.ColorTranslator]::FromHtml('#FFCB4D'),
        [System.Drawing.ColorTranslator]::FromHtml('#FFB22B')
    )
    $blend.Positions = [single[]]@(0.0, 0.52, 1.0)
    $brush.InterpolationColors = $blend
    $g.FillPath($brush, $path)

    # Folded corner flap.
    $flap = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $points = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new([single]($right - $fold), [single]($bottom - $fold)),
        [System.Drawing.PointF]::new([single]$right, [single]($bottom - $fold)),
        [System.Drawing.PointF]::new([single]($right - $fold), [single]$bottom)
    )
    $flap.AddPolygon($points)
    $flapRect = [System.Drawing.RectangleF]::new([single]($right - $fold), [single]($bottom - $fold), [single]$fold, [single]$fold)
    $flapBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($flapRect, [System.Drawing.ColorTranslator]::FromHtml('#FFF7D6'), [System.Drawing.ColorTranslator]::FromHtml('#FFD26B'), [single]45)
    $g.FillPath($flapBrush, $flap)

    $creaseWidth = [single]([Math]::Max(1.5, $R * 0.004))
    $crease = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(90, 184, 120, 16), $creaseWidth)
    $g.DrawLine($crease, [single]$right, [single]($bottom - $fold), [single]($right - $fold), [single]$bottom)

    # Faint rim so it reads on light backgrounds.
    $border = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(55, 214, 138, 20), $creaseWidth)
    $g.DrawPath($border, $path)

    # Three text lines.
    $lineWidth = [single]([Math]::Max(1.2 * $ss, $R * 0.052))
    $linePen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(240, 112, 70, 8), $lineWidth)
    $linePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $linePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $lx = $left + $R * 0.215
    if ($size -le 20) {
        # At 16-20 px three lines turn to mush: use two bolder lines instead.
        $lineWidth = [single]([Math]::Max(1.45 * $ss, $R * 0.060))
        $linePen.Width = $lineWidth
        $g.DrawLine($linePen, [single]$lx, [single]($top + $R * 0.360), [single]($lx + $R * 0.455), [single]($top + $R * 0.360))
        $g.DrawLine($linePen, [single]$lx, [single]($top + $R * 0.590), [single]($lx + $R * 0.300), [single]($top + $R * 0.590))
    }
    else {
        $g.DrawLine($linePen, [single]$lx, [single]($top + $R * 0.325), [single]($lx + $R * 0.455), [single]($top + $R * 0.325))
        $g.DrawLine($linePen, [single]$lx, [single]($top + $R * 0.475), [single]($lx + $R * 0.395), [single]($top + $R * 0.475))
        $g.DrawLine($linePen, [single]$lx, [single]($top + $R * 0.625), [single]($lx + $R * 0.255), [single]($top + $R * 0.625))
    }

    $small = [System.Drawing.Bitmap]::new($size, $size)
    $sg = [System.Drawing.Graphics]::FromImage($small)
    $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $sg.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $dest = [System.Drawing.Rectangle]::new(0, 0, $size, $size)
    $sg.DrawImage($big, $dest, 0, 0, [int]$R, [int]$R, [System.Drawing.GraphicsUnit]::Pixel)
    $sg.Dispose()

    $linePen.Dispose()
    $border.Dispose()
    $crease.Dispose()
    $flapBrush.Dispose()
    $flap.Dispose()
    $brush.Dispose()
    $path.Dispose()
    $g.Dispose()
    $big.Dispose()

    return $small
}

function Get-DibBytes([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width
    $h = $bmp.Height
    $ms = [System.IO.MemoryStream]::new()
    $bw = [System.IO.BinaryWriter]::new($ms)

    $bw.Write([int]40)
    $bw.Write([int]$w)
    $bw.Write([int]($h * 2))
    $bw.Write([int16]1)
    $bw.Write([int16]32)
    $bw.Write([int]0)
    $bw.Write([int]0)
    $bw.Write([int]0)
    $bw.Write([int]0)
    $bw.Write([int]0)
    $bw.Write([int]0)

    for ($y = $h - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $w; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $bw.Write([byte]$c.B)
            $bw.Write([byte]$c.G)
            $bw.Write([byte]$c.R)
            $bw.Write([byte]$c.A)
        }
    }

    $rowBytes = [int]([Math]::Ceiling($w / 32.0) * 4)
    $zero = [byte[]]::new($rowBytes)
    for ($y = 0; $y -lt $h; $y++) {
        $bw.Write($zero)
    }

    $bw.Flush()
    $bytes = $ms.ToArray()
    $bw.Dispose()
    $ms.Dispose()
    return ,$bytes
}

$sizes = [int[]]@(16, 20, 24, 32, 40, 48, 64, 96, 128, 256)
$payloads = @{}
$bitmaps = @{}

foreach ($s in $sizes) {
    $bmp = New-NoteBitmap $s
    $bitmaps[$s] = $bmp

    if ($s -le 64) {
        $payloads[$s] = Get-DibBytes $bmp
    }
    else {
        $ms = [System.IO.MemoryStream]::new()
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $payloads[$s] = $ms.ToArray()
        $ms.Dispose()
    }

    if ($s -eq 256) { $bmp.Save((Join-Path $previewDir 'preview-256.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    if ($s -eq 48)  { $bmp.Save((Join-Path $previewDir 'preview-48.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    if ($s -eq 32)  { $bmp.Save((Join-Path $previewDir 'preview-32.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    if ($s -eq 16)  { $bmp.Save((Join-Path $previewDir 'preview-16.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
}

# Preview sheet: 16/24/32/48/64 enlarged 3x to judge small-size legibility.
$sheetWidth = 8 + (16 * 3 + 12) + (24 * 3 + 12) + (32 * 3 + 12) + (48 * 3 + 12) + (64 * 3 + 8)
$sheet = [System.Drawing.Bitmap]::new($sheetWidth, 220)
$sg = [System.Drawing.Graphics]::FromImage($sheet)
$sg.Clear([System.Drawing.Color]::FromArgb(245, 245, 245))
$sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$sheetX = 8
foreach ($s in @(16, 24, 32, 48, 64)) {
    $sg.DrawImage($bitmaps[$s], $sheetX, 10, $s * 3, $s * 3)
    $sheetX += ($s * 3) + 12
}
$sg.Dispose()
$sheet.Save((Join-Path $previewDir 'preview-sizes.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose()

$fs = [System.IO.File]::Open($out, [System.IO.FileMode]::Create)
$bw = [System.IO.BinaryWriter]::new($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + 16 * $sizes.Count
foreach ($s in $sizes) {
    $bytes = $payloads[$s]
    $dim = 0
    if ($s -lt 256) { $dim = $s }
    $bw.Write([byte]$dim)
    $bw.Write([byte]$dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $bytes.Length
}

foreach ($s in $sizes) {
    $bw.Write($payloads[$s])
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()

foreach ($s in $sizes) { $bitmaps[$s].Dispose() }

Write-Host ("icon -> " + $out)
