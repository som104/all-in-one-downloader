$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$OutIco = Join-Path $Root "app.ico"

function New-LogoBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [float]($size * 0.06)
    $w = [float]($size - 2 * $pad)
    $r = [float]($size * 0.22)

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($pad, $pad, $d, $d, 180, 90)
    $path.AddArc($pad + $w - $d, $pad, $d, $d, 270, 90)
    $path.AddArc($pad + $w - $d, $pad + $w - $d, $d, $d, 0, 90)
    $path.AddArc($pad, $pad + $w - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $rect = New-Object System.Drawing.RectangleF($pad, $pad, $w, $w)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 99, 102, 241),
        [System.Drawing.Color]::FromArgb(255, 6, 182, 212),
        45.0
    )
    $g.FillPath($grad, $path)

    $penBorder = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(85, 255, 255, 255), [Math]::Max(1.0, $size * 0.02))
    $g.DrawPath($penBorder, $path)

    $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(75, 255, 255, 255), [Math]::Max(1.2, $size * 0.04))
    $g.DrawEllipse($ringPen, [float]($size * 0.19), [float]($size * 0.16), [float]($size * 0.62), [float]($size * 0.50))

    $cx = $size * 0.45
    $cy = $size * 0.40
    $triH = $size * 0.24
    $triW = $size * 0.21
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(($cx - $triW * 0.45), ($cy - $triH * 0.50))),
        (New-Object System.Drawing.PointF(($cx + $triW * 0.55), $cy)),
        (New-Object System.Drawing.PointF(($cx - $triW * 0.45), ($cy + $triH * 0.50)))
    )
    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillPolygon($whiteBrush, $pts)

    $wavePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(245, 255, 255, 255), [Math]::Max(1.4, $size * 0.055))
    $wavePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $wavePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($wavePen, [float]($size * 0.48), [float]($size * 0.28), [float]($size * 0.20), [float]($size * 0.24), -55, 110)
    $g.DrawArc($wavePen, [float]($size * 0.54), [float]($size * 0.23), [float]($size * 0.24), [float]($size * 0.34), -55, 110)

    $arrowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(250, 255, 255, 255))
    $barW = $size * 0.46
    $barH = [Math]::Max(2.0, $size * 0.075)
    $barX = ($size - $barW) / 2.0
    $barY = $size * 0.77
    $g.FillRectangle($arrowBrush, [float]$barX, [float]$barY, [float]$barW, [float]$barH)

    $midX = $size * 0.50
    $chevY = $size * 0.62
    $chevW = $size * 0.16
    $chevH = $size * 0.11
    $chevPts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(($midX - $chevW), $chevY)),
        (New-Object System.Drawing.PointF(($midX + $chevW), $chevY)),
        (New-Object System.Drawing.PointF($midX, ($chevY + $chevH)))
    )
    $g.FillPolygon($arrowBrush, $chevPts)

    $g.Dispose(); $grad.Dispose(); $penBorder.Dispose(); $ringPen.Dispose(); $whiteBrush.Dispose(); $wavePen.Dispose(); $arrowBrush.Dispose(); $path.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 64, 256)
$pngStreams = @()
foreach ($s in $sizes) {
    $bmp = New-LogoBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $pngStreams += ,($ms.ToArray())
    $ms.Dispose()
}

$fs = New-Object System.IO.FileStream($OutIco, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $pngStreams[$i]
    $dimByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dimByte)
    $bw.Write($dimByte)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}
foreach ($data in $pngStreams) { $bw.Write($data) }
$bw.Flush(); $bw.Close(); $fs.Close()
Write-Host "Generated icon: $OutIco"
