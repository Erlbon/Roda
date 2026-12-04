<#
  Make-RodaMark.ps1 - Roda's own mark, the wheel (question 1534B, Erlend 4 Dec 2026), in place of Cairo's circle
  (Roda carries nothing of Cairo's name or look). Writes:
    Cairo Desktop\Cairo Desktop\Application.ico         Roda.exe's icon and the icon of every Roda window without its own
                                                        (slate rounded square, amber rim and spokes, gold hub; 16-256 px)
    Cairo Desktop\Cairo Desktop\Resources\cairoMenuDefault.png   the Programs button's mark in the Cairo themes (white)
    Cairo Desktop\Cairo Desktop\Resources\cairoMenuBlack.png     the same on light bars (black)
  The file names stay, so nothing that loads them changes. The wheel is the 1534 draft as picked: on a 100 x 100 grid,
  rim r 30 (9 wide), hub r 7, four spokes from 7 to 28 from the middle (5 wide), turned 45 degrees (Erlend). Dev tool, not shipped. ASCII only.
    powershell -NoProfile -File art\Make-RodaMark.ps1 [-Sheet <png>]
#>
param([string]$Sheet = '')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repo = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $repo 'Cairo Desktop\Cairo Desktop'

$SlateC = [System.Drawing.Color]::FromArgb(255, 0x17, 0x1C, 0x27)
$AmberC = [System.Drawing.Color]::FromArgb(255, 0xE8, 0xA3, 0x3D)
$GoldC = [System.Drawing.Color]::FromArgb(255, 0xF6, 0xC7, 0x6A)

function New-RoundRect([single]$X, [single]$Y, [single]$W, [single]$H, [single]$R) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $R
    $p.AddArc($X, $Y, $d, $d, 180, 90); $p.AddArc($X + $W - $d, $Y, $d, $d, 270, 90)
    $p.AddArc($X + $W - $d, $Y + $H - $d, $d, $d, 0, 90); $p.AddArc($X, $Y + $H - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}

function Draw-Wheel([System.Drawing.Graphics]$G, [System.Drawing.Color]$Rim, [System.Drawing.Color]$Hub) {
    # the wheel on the 100 x 100 grid (the caller has scaled the graphics)
    $rp = New-Object System.Drawing.Pen $Rim, 9
    $G.DrawEllipse($rp, 20, 20, 60, 60); $rp.Dispose()
    $sp = New-Object System.Drawing.Pen $Rim, 5
    $sp.StartCap = 'Round'; $sp.EndCap = 'Round'
    # the spokes turned 45 degrees, corner to corner (Erlend 4 Dec 2026)
    $st = $G.Save(); $G.TranslateTransform(50, 50); $G.RotateTransform(45); $G.TranslateTransform(-50, -50)
    $G.DrawLine($sp, 50, 43, 50, 22); $G.DrawLine($sp, 50, 57, 50, 78)
    $G.DrawLine($sp, 43, 50, 22, 50); $G.DrawLine($sp, 57, 50, 78, 50); $sp.Dispose()
    $G.Restore($st)
    $hb = New-Object System.Drawing.SolidBrush $Hub
    $G.FillEllipse($hb, 43, 43, 14, 14); $hb.Dispose()
}

function New-IconBitmap([int]$Size) {
    # the mark on its slate square, drawn at 4x and scaled down (smooth at 16 px too)
    $big = 4 * $Size
    $hb = New-Object System.Drawing.Bitmap $big, $big, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($hb)
    $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
    $k = $big / 100.0; $g.ScaleTransform([single]$k, [single]$k)
    $sb = New-Object System.Drawing.SolidBrush $SlateC
    $g.FillPath($sb, (New-RoundRect 0 0 100 100 18)); $sb.Dispose()
    Draw-Wheel $g $AmberC $GoldC
    $g.Dispose()
    $bmp = New-Object System.Drawing.Bitmap $Size, $Size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g2 = [System.Drawing.Graphics]::FromImage($bmp)
    $g2.InterpolationMode = 'HighQualityBicubic'; $g2.PixelOffsetMode = 'HighQuality'; $g2.Clear([System.Drawing.Color]::Transparent)
    $g2.DrawImage($hb, 0, 0, $Size, $Size)
    $g2.Dispose(); $hb.Dispose()
    return $bmp
}

function Get-IconImage([int]$Size) {
    # 256 px as PNG inside the icon (Windows' own rule for that size); the others as plain 32-bit images
    $bmp = New-IconBitmap $Size
    $ms = New-Object System.IO.MemoryStream
    if ($Size -ge 256) { $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); return , $ms.ToArray() }
    $w = New-Object System.IO.BinaryWriter($ms)
    $w.Write([int]40); $w.Write([int]$Size); $w.Write([int]($Size * 2)); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
    for ($y = $Size - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $Size; $x++) { $c = $bmp.GetPixel($x, $y); $w.Write([byte]$c.B); $w.Write([byte]$c.G); $w.Write([byte]$c.R); $w.Write([byte]$c.A) }
    }
    $maskRow = [int]([Math]::Ceiling($Size / 32.0) * 4)
    $w.Write((New-Object byte[] ($maskRow * $Size)))
    $bmp.Dispose(); $w.Flush()
    return , $ms.ToArray()
}

function Write-Ico([string]$To) {
    $sizes = @(16, 20, 24, 32, 40, 48, 64, 256)
    $imgs = @(foreach ($sz in $sizes) { , (Get-IconImage $sz) })
    $out = New-Object System.IO.MemoryStream; $w = New-Object System.IO.BinaryWriter($out)
    $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count)
    $off = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $d = $(if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] })
        $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$imgs[$i].Length); $w.Write([int]$off)
        $off += $imgs[$i].Length
    }
    foreach ($b in $imgs) { $w.Write($b) }
    $w.Flush()
    [IO.File]::WriteAllBytes($To, $out.ToArray())
    $ic = New-Object System.Drawing.Icon $To, 32, 32; $bb = $ic.ToBitmap(); $ok = ($bb.Width -eq 32); $bb.Dispose(); $ic.Dispose()
    if (-not $ok) { throw "$To does not read back at 32 px" }
}

function Write-MenuGlyph([string]$To, [System.Drawing.Color]$C) {
    # the Programs button's mark: 76 x 44 like Cairo's, the wheel 40 px high in the middle, one colour, no square
    $bmp = New-Object System.Drawing.Bitmap 76, 44, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
    $g.TranslateTransform(18, -8); $g.ScaleTransform(0.6, 0.6)   # grid 20-80 -> 30-66 across, 4-40 down
    Draw-Wheel $g $C $C
    $g.Dispose(); $bmp.Save($To, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

Write-Ico (Join-Path $proj 'Application.ico')
Write-MenuGlyph (Join-Path $proj 'Resources\cairoMenuDefault.png') ([System.Drawing.Color]::White)
Write-MenuGlyph (Join-Path $proj 'Resources\cairoMenuBlack.png') ([System.Drawing.Color]::Black)
Write-Host 'wrote Application.ico, cairoMenuDefault.png, cairoMenuBlack.png'

if ($Sheet) {
    # what the mark looks like: the icon at 256, 48, 32 and 16 px on a dark and a light background, and both glyphs
    $sb = New-Object System.Drawing.Bitmap 760, 330
    $sg = [System.Drawing.Graphics]::FromImage($sb)
    $sg.Clear([System.Drawing.Color]::FromArgb(255, 0x1E, 0x25, 0x35))
    $lb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0xF5, 0xF6, 0xFA)); $sg.FillRectangle($lb, 380, 0, 380, 330); $lb.Dispose()
    foreach ($x0 in @(10, 390)) {
        $ic = New-Object System.Drawing.Icon (Join-Path $proj 'Application.ico'), 256, 256; $bb = $ic.ToBitmap()
        $sg.DrawImage($bb, [single]$x0, [single]10, [single]256, [single]256); $bb.Dispose(); $ic.Dispose()
        $yy = 10
        foreach ($sz in @(48, 32, 16)) {
            $ic = New-Object System.Drawing.Icon (Join-Path $proj 'Application.ico'), $sz, $sz; $bb = $ic.ToBitmap()
            $sg.DrawImage($bb, [single]($x0 + 280), [single]$yy, [single]$bb.Width, [single]$bb.Height); $yy += $bb.Height + 14; $bb.Dispose(); $ic.Dispose()
        }
    }
    $gw = [System.Drawing.Image]::FromFile((Join-Path $proj 'Resources\cairoMenuDefault.png')); $sg.DrawImage($gw, 10, 278, 76, 44); $gw.Dispose()
    $gb = [System.Drawing.Image]::FromFile((Join-Path $proj 'Resources\cairoMenuBlack.png')); $sg.DrawImage($gb, 390, 278, 76, 44); $gb.Dispose()
    $sg.Dispose(); $sb.Save($Sheet, [System.Drawing.Imaging.ImageFormat]::Png); $sb.Dispose()
    Write-Host "sheet: $Sheet"
}
