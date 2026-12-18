# Generates assets/xagent.ico from vector drawing code.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File build\make-icon.ps1

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root "assets"
New-Item -ItemType Directory -Force $assets | Out-Null
$outFile = Join-Path $assets "xagent.ico"

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $scale = $size / 256.0
    $margin = [float][Math]::Max(1.0, 14 * $scale)
    $radius = [float](52 * $scale)
    $path = New-RoundedPath $margin $margin ($size - 2 * $margin) ($size - 2 * $margin) $radius

    $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 16, 20, 24))
    $g.FillPath($bg, $path)

    if ($size -ge 24) {
        $border = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 42, 49, 56), [float][Math]::Max(1.0, 2 * $scale))
        $g.DrawPath($border, $path)
        $border.Dispose()
    }

    $cx = $size / 2.0
    $cy = $size / 2.0
    $arm = [float](62 * $scale)
    $stroke = [float](30 * $scale)

    $white = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 245, 247, 250), $stroke)
    $cyan = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 77, 208, 225), $stroke)
    foreach ($pen in @($white, $cyan)) {
        $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    }

    $g.DrawLine($white, [float]($cx - $arm), [float]($cy - $arm), [float]($cx + $arm), [float]($cy + $arm))
    $g.DrawLine($cyan, [float]($cx - $arm), [float]($cy + $arm), [float]($cx + $arm), [float]($cy - $arm))

    $white.Dispose()
    $cyan.Dispose()
    $bg.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

function Get-IconPng([System.Drawing.Bitmap]$bmp) {
    $stream = New-Object System.IO.MemoryStream
    $bmp.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()
    $stream.Dispose()
    return $bytes
}

function Get-IconDib([System.Drawing.Bitmap]$bmp) {
    $size = $bmp.Width
    $rect = New-Object System.Drawing.Rectangle(0, 0, $size, $size)
    $locked = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $stride = $locked.Stride
    $pixels = New-Object byte[] ($stride * $size)
    [System.Runtime.InteropServices.Marshal]::Copy($locked.Scan0, $pixels, 0, $pixels.Length)
    $bmp.UnlockBits($locked)

    $maskRow = [int]([Math]::Ceiling($size / 32.0) * 4)
    $xorSize = $stride * $size
    $maskSize = $maskRow * $size
    $mask = New-Object byte[] $maskSize

    for ($y = 0; $y -lt $size; $y++) {
        $sourceRow = ($size - 1 - $y) * $stride
        $maskStart = $y * $maskRow
        for ($x = 0; $x -lt $size; $x++) {
            if ($pixels[$sourceRow + $x * 4 + 3] -eq 0) {
                $index = $maskStart + [int][Math]::Floor($x / 8)
                $bit = 7 - ($x % 8)
                $mask[$index] = $mask[$index] -bor ([byte](1 -shl $bit))
            }
        }
    }

    $stream = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter($stream)

    # BITMAPINFOHEADER
    $writer.Write([uint32]40)
    $writer.Write([int32]$size)
    $writer.Write([int32]($size * 2))
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]0)
    $writer.Write([uint32]($xorSize + $maskSize))
    $writer.Write([int32]0)
    $writer.Write([int32]0)
    $writer.Write([uint32]0)
    $writer.Write([uint32]0)

    # XOR bitmap, bottom-up
    for ($y = $size - 1; $y -ge 0; $y--) {
        $writer.Write($pixels, ($y * $stride), ($size * 4))
    }
    # AND mask, bottom-up
    $writer.Write($mask, 0, $mask.Length)

    $writer.Flush()
    $bytes = $stream.ToArray()
    $writer.Dispose()
    $stream.Dispose()
    return $bytes
}

$payloads = New-Object System.Collections.ArrayList
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    try {
        if ($size -eq 256) {
            [void]$payloads.Add([pscustomobject]@{ Size = $size; Data = (Get-IconPng $bmp) })
        } else {
            [void]$payloads.Add([pscustomobject]@{ Size = $size; Data = (Get-IconDib $bmp) })
        }
    } finally {
        $bmp.Dispose()
    }
}

$stream = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter($stream)

# ICONDIR
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$payloads.Count)

# ICONDIRENTRY
$offset = 6 + 16 * $payloads.Count
foreach ($payload in $payloads) {
    $dim = if ($payload.Size -eq 256) { 0 } else { $payload.Size }
    $writer.Write([byte]$dim)   # width
    $writer.Write([byte]$dim)   # height
    $writer.Write([byte]0)      # palette
    $writer.Write([byte]0)      # reserved
    $writer.Write([uint16]1)    # planes
    $writer.Write([uint16]32)   # bits per pixel
    $writer.Write([uint32]$payload.Data.Length)
    $writer.Write([uint32]$offset)
    $offset += $payload.Data.Length
}

foreach ($payload in $payloads) {
    $writer.Write($payload.Data, 0, $payload.Data.Length)
}

$writer.Flush()
[System.IO.File]::WriteAllBytes($outFile, $stream.ToArray())
$writer.Dispose()
$stream.Dispose()

Write-Host "Wrote $outFile ($((Get-Item $outFile).Length) bytes)"
