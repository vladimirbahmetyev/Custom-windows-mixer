# Генерирует SoundControl\app.ico и installer\icon-256.png: белая звуковая волна на синем скруглённом квадрате.
# Волна — «Sound 2» из Software Mansion Curved Line Icons (CC BY 4.0, svgrepo.com/svg/506325).
# Результат лежит в репозитории; запускать вручную, если захочется поменять иконку:
#   powershell -ExecutionPolicy Bypass -File installer\make-icon.ps1
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

$out = Join-Path $PSScriptRoot '..\SoundControl\app.ico'
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
# полоски волны в координатах viewBox 0..24: x, y1, y2 (как в SVG)
$bars = @(@(3, 11, 13), @(6, 8, 16), @(9, 10, 14), @(12, 7, 17), @(15, 4, 20), @(18, 9, 15), @(21, 11, 13))

$pngs = foreach ($s in $sizes) {
  $bmp = New-Object System.Drawing.Bitmap($s, $s)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'
  $g.PixelOffsetMode = 'HighQuality'
  $g.Clear([System.Drawing.Color]::Transparent)

  # скруглённый квадрат
  $r = [Math]::Max(2, [int]($s * 0.22))
  $path = New-Object System.Drawing.Drawing2D.GraphicsPath
  $d = $r * 2; $w = $s - 1
  $path.AddArc(0, 0, $d, $d, 180, 90)
  $path.AddArc($w - $d, 0, $d, $d, 270, 90)
  $path.AddArc($w - $d, $w - $d, $d, $d, 0, 90)
  $path.AddArc(0, $w - $d, $d, $d, 90, 90)
  $path.CloseFigure()
  $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 0)), (New-Object System.Drawing.Point($s, $s)),
    [System.Drawing.Color]::FromArgb(255, 76, 194, 255), [System.Drawing.Color]::FromArgb(255, 0, 103, 192))
  $g.FillPath($bg, $path)

  # волна: вписываем viewBox 24x24 в 76% иконки, по центру
  $k = $s * 0.76 / 24.0
  $off = ($s - 24 * $k) / 2
  $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, [single][Math]::Max(1.2, 2.0 * $k))
  $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
  foreach ($b in $bars) {
    $x = [single]($off + $b[0] * $k)
    $g.DrawLine($pen, $x, [single]($off + $b[1] * $k), $x, [single]($off + $b[2] * $k))
  }

  $g.Dispose()
  $ms = New-Object System.IO.MemoryStream
  $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  ,@($s, $ms.ToArray())
}

# ICO-контейнер с PNG внутри (поддерживается с Vista)
$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
  $s = $p[0]; $data = $p[1]
  $dim = if ($s -ge 256) { 0 } else { $s }
  $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
  $bw.Write([uint16]1); $bw.Write([uint16]32)
  $bw.Write([uint32]$data.Length); $bw.Write([uint32]$offset)
  $offset += $data.Length
}
foreach ($p in $pngs) { $bw.Write([byte[]]$p[1]) }
$bw.Close()

# PNG 256 для README
$png = Join-Path $PSScriptRoot 'icon-256.png'
[System.IO.File]::WriteAllBytes($png, ($pngs | Where-Object { $_[0] -eq 256 })[1])
Write-Host "Готово: $png"
Write-Host "Готово: $out"
