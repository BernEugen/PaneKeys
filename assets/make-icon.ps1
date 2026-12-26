<#
Draws src/PaneKeys/Assets/App.ico: a window on a blue key, the same picture as icon.svg.
Every size is drawn on its own with edges on whole pixels, because a scaled-down picture is blurry in the tray.
After changing the picture, change icon.svg too.
#>
param([string]$OutFile = (Join-Path $PSScriptRoot '..\src\PaneKeys\Assets\App.ico'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$dark = [Drawing.Color]::FromArgb(0x0A, 0x4A, 0x85)
$blue = [Drawing.Color]::FromArgb(0x2F, 0x8F, 0xE0)

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $d = 2 * $r
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $path
}

function New-Picture([int]$size) {
    # Lengths are in 64ths of the icon, as in icon.svg, rounded to whole pixels.
    $px = { param($units) [int][Math]::Max(1, [Math]::Round($units * $size / 64, [MidpointRounding]::AwayFromZero)) }
    $margin = & $px 4
    $side = & $px 4
    $lip = & $px 9
    $inset = & $px 13
    $top = & $px 9
    $bar = & $px 8
    $base = $size - 2 * $margin
    $winX = $margin + $inset
    $winY = $margin + $top
    $winW = $base - 2 * $inset
    $winH = $base - $lip - $top - (& $px 10)
    $unit = $size / 64

    $bitmap = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'Half'
    $g.FillPath([Drawing.SolidBrush]::new($dark), (New-RoundRect $margin $margin $base $base (13 * $unit)))
    $g.FillPath([Drawing.SolidBrush]::new($blue),
        (New-RoundRect ($margin + $side) $margin ($base - 2 * $side) ($base - $lip) (11 * $unit)))
    $window = New-RoundRect $winX $winY $winW $winH (4 * $unit)
    $g.FillPath([Drawing.Brushes]::White, $window)
    # The title bar is the top of the window shape, so it keeps the rounded corners.
    $region = [Drawing.RectangleF]::new($winX, $winY, $winW, $bar)
    $g.SetClip($region)
    $g.FillPath([Drawing.SolidBrush]::new($dark), $window)
    $g.Dispose()
    $bitmap
}

function Get-PngBytes($bitmap) {
    $stream = [IO.MemoryStream]::new()
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    , $stream.ToArray()
}

# Uncompressed, for programs that read only the old icon format.
function Get-DibBytes($bitmap) {
    $size = $bitmap.Width
    $stream = [IO.MemoryStream]::new()
    $w = [IO.BinaryWriter]::new($stream)
    $w.Write([int]40); $w.Write([int]$size); $w.Write([int](2 * $size)); $w.Write([int16]1); $w.Write([int16]32)
    0..5 | ForEach-Object { $w.Write([int]0) }
    for ($y = $size - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $size; $x++) { $w.Write($bitmap.GetPixel($x, $y).ToArgb()) }
    }
    $maskRow = [int][Math]::Ceiling($size / 32) * 4
    $w.Write([byte[]]::new($maskRow * $size))
    , $stream.ToArray()
}

$images = foreach ($size in 16, 20, 24, 32, 40, 48, 64, 256) {
    $bitmap = New-Picture $size
    [pscustomobject]@{ Size = $size; Bytes = if ($size -ge 256) { Get-PngBytes $bitmap } else { Get-DibBytes $bitmap } }
    $bitmap.Dispose()
}

$file = [IO.MemoryStream]::new()
$out = [IO.BinaryWriter]::new($file)
$out.Write([int16]0); $out.Write([int16]1); $out.Write([int16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($image in $images) {
    $out.Write([byte]($image.Size % 256)); $out.Write([byte]($image.Size % 256)); $out.Write([int16]0)
    $out.Write([int16]1); $out.Write([int16]32); $out.Write([int]$image.Bytes.Length); $out.Write([int]$offset)
    $offset += $image.Bytes.Length
}
foreach ($image in $images) { $out.Write([byte[]]$image.Bytes) }
[IO.File]::WriteAllBytes([IO.Path]::GetFullPath($OutFile), $file.ToArray())
"$OutFile, $($file.Length) bytes, sizes $($images.Size -join ', ')"
