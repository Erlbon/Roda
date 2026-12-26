<#
  Make-RodaMark.ps1 - Roda's own mark, the wheel (question 1534B, the owner 4 Dec 2026), in place of Cairo's circle
  (Roda carries nothing of Cairo's name or look). Writes:
    src\Roda\Application.ico                       Roda.exe's icon and the icon of every Roda window without its own
                                                   (slate rounded square, amber rim and spokes, gold hub; 16-256 px)
    src\Roda\ApplicationLight.ico                  the light mark (2170B, 7 Dec 2026): Roda's windows show it under a
                                                   light theme; Roda.exe keeps the dark one (2171 Keep as is)
    src\Roda\Resources\rodaMenuDefault.png         the Programs button's mark in the default themes (white)
    src\Roda\Resources\rodaMenuBlack.png           the same on light bars (black)
    src\Roda\Resources\Welcome\rodaIcon.png        the Welcome window's picture: the icon, 107 x 105 (1870B, 6 Dec 2026)
    src\Roda.Common\Resources\dialogIconRoda.png   the message boxes' default picture: the wheel alone, 146 x 146, in
                                                   the see-through black of the other message-box pictures (1870B)
  The wheel, since 11 Dec 2026 the loading screen's (before: the 1534 draft, four spokes): on a 100 x 100 grid,
  rim r 31 (7 wide), hub r 8, eight spokes from 5 to 29 from the middle (4.2 wide). Dev tool, not shipped. ASCII only.
    powershell -NoProfile -File art\Make-RodaMark.ps1 [-Sheet <png>]
#>
param([string]$Sheet = '')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repo = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $repo 'src\Roda'

$SlateC = [System.Drawing.Color]::FromArgb(255, 0x17, 0x1C, 0x27)
$AmberC = [System.Drawing.Color]::FromArgb(255, 0xE8, 0xA3, 0x3D)
$GoldC = [System.Drawing.Color]::FromArgb(255, 0xF6, 0xC7, 0x6A)
# Roda change (7 Dec 2026, 2170B): the light mark, for Roda's windows under a light theme. A near-white square with a
# thin grey edge (so it does not melt into a light title bar), the wheel in a deeper amber, the hub in today's amber.
# 2171 Keep as is: Roda.exe keeps the dark mark (Application.ico).
$Dark = @{ Square = $SlateC; Edge = $null; Rim = $AmberC; Hub = $GoldC }
$Light = @{
    Square = [System.Drawing.Color]::FromArgb(255, 0xF5, 0xF6, 0xFA)
    Edge   = [System.Drawing.Color]::FromArgb(255, 0xD5, 0xD9, 0xE2)
    Rim    = [System.Drawing.Color]::FromArgb(255, 0xC7, 0x7F, 0x1A)
    Hub    = $AmberC
}

function New-RoundRect([single]$X, [single]$Y, [single]$W, [single]$H, [single]$R) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $R
    $p.AddArc($X, $Y, $d, $d, 180, 90); $p.AddArc($X + $W - $d, $Y, $d, $d, 270, 90)
    $p.AddArc($X + $W - $d, $Y + $H - $d, $d, $d, 0, 90); $p.AddArc($X, $Y + $H - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}

function Draw-Wheel([System.Drawing.Graphics]$G, [System.Drawing.Color]$Rim, [System.Drawing.Color]$Hub) {
    # the wheel on the 100 x 100 grid (the caller has scaled the graphics)
    # 11 Dec 2026 (the owner): the loading screen's wheel (WheelArt): rim r 31, 7 wide; eight spokes 5-29, 4.2 wide; hub r 8
    $rp = New-Object System.Drawing.Pen $Rim, 7
    $G.DrawEllipse($rp, 19, 19, 62, 62); $rp.Dispose()
    $sp = New-Object System.Drawing.Pen $Rim, ([single]4.2)
    for ($i = 0; $i -lt 8; $i++) {
        $a = ($i + 0.5) * [Math]::PI / 4; $c = [Math]::Cos($a); $n = [Math]::Sin($a)
        $G.DrawLine($sp, [single](50 + 5 * $c), [single](50 + 5 * $n), [single](50 + 29 * $c), [single](50 + 29 * $n))
    }
    $sp.Dispose()
    $hb = New-Object System.Drawing.SolidBrush $Hub
    $G.FillEllipse($hb, 42, 42, 16, 16); $hb.Dispose()
}

function New-IconBitmap([int]$Size, $P = $Dark) {
    # the mark on its square (dark: slate; light: 2170B), drawn at 4x and scaled down (smooth at 16 px too)
    $big = 4 * $Size
    $hb = New-Object System.Drawing.Bitmap $big, $big, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($hb)
    $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
    $k = $big / 100.0; $g.ScaleTransform([single]$k, [single]$k)
    $sb = New-Object System.Drawing.SolidBrush $P.Square
    $g.FillPath($sb, (New-RoundRect 0 0 100 100 18)); $sb.Dispose()
    if ($P.Edge) { $ep = New-Object System.Drawing.Pen $P.Edge, 3; $g.DrawPath($ep, (New-RoundRect 1.5 1.5 97 97 16.5)); $ep.Dispose() }
    # the wheel a fifth larger than the grid's, so it fills the square (11 Dec 2026)
    $g.TranslateTransform(50, 50); $g.ScaleTransform(1.2, 1.2); $g.TranslateTransform(-50, -50)
    Draw-Wheel $g $P.Rim $P.Hub
    $g.Dispose()
    $bmp = New-Object System.Drawing.Bitmap $Size, $Size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g2 = [System.Drawing.Graphics]::FromImage($bmp)
    $g2.InterpolationMode = 'HighQualityBicubic'; $g2.PixelOffsetMode = 'HighQuality'; $g2.Clear([System.Drawing.Color]::Transparent)
    $g2.DrawImage($hb, 0, 0, $Size, $Size)
    $g2.Dispose(); $hb.Dispose()
    return $bmp
}

function Get-IconImage([int]$Size, $P = $Dark) {
    # 256 px as PNG inside the icon (Windows' own rule for that size); the others as plain 32-bit images
    $bmp = New-IconBitmap $Size $P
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

function Write-Ico([string]$To, $P = $Dark) {
    $sizes = @(16, 20, 24, 32, 40, 48, 64, 256)
    $imgs = @(foreach ($sz in $sizes) { , (Get-IconImage $sz $P) })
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

function Write-PictureIcon([string]$To) {
    # 1870B: the icon as a picture, 105 px on the 107 x 105 canvas the Welcome and App Grabber windows were laid out for
    $bmp = New-Object System.Drawing.Bitmap 107, 105, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    $ic = New-IconBitmap 105; $g.DrawImage($ic, 1, 0, 105, 105); $ic.Dispose()
    $g.Dispose(); $bmp.Save($To, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

function Write-DialogMark([string]$To) {
    # 1870B: the message boxes' default picture, 146 x 146 like the others there, which are black at alpha 158 (grey on
    # the dialog's light background); the wheel alone, its rim nearly filling the picture
    $c = [System.Drawing.Color]::FromArgb(158, 0, 0, 0)
    $bmp = New-Object System.Drawing.Bitmap 146, 146, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
    $k = 142.0 / 69.0   # the rim's outer edge (grid 15.5 to 84.5) across 142 px, 2 px free on each side
    $g.TranslateTransform([single](73 - 50 * $k), [single](73 - 50 * $k)); $g.ScaleTransform([single]$k, [single]$k)
    # one colour drawn once over a transparent layer, so where rim, spokes and hub overlap the grey does not darken
    $layer = New-Object System.Drawing.Bitmap 146, 146, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $lg = [System.Drawing.Graphics]::FromImage($layer)
    $lg.SmoothingMode = 'AntiAlias'; $lg.Clear([System.Drawing.Color]::Transparent)
    $lg.Transform = $g.Transform
    Draw-Wheel $lg ([System.Drawing.Color]::Black) ([System.Drawing.Color]::Black)
    $lg.Dispose(); $g.Dispose()
    for ($y = 0; $y -lt 146; $y++) {
        for ($x = 0; $x -lt 146; $x++) {
            $a = $layer.GetPixel($x, $y).A
            if ($a -gt 0) { $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb([int][Math]::Round($a * $c.A / 255.0), 0, 0, 0)) }
        }
    }
    $layer.Dispose()
    $bmp.Save($To, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

Write-Ico (Join-Path $proj 'Application.ico')
Write-Ico (Join-Path $proj 'ApplicationLight.ico') $Light
Write-MenuGlyph (Join-Path $proj 'Resources\rodaMenuDefault.png') ([System.Drawing.Color]::White)
Write-MenuGlyph (Join-Path $proj 'Resources\rodaMenuBlack.png') ([System.Drawing.Color]::Black)
Write-PictureIcon (Join-Path $proj 'Resources\Welcome\rodaIcon.png')
Write-DialogMark (Join-Path $repo 'src\Roda.Common\Resources\dialogIconRoda.png')
Write-Host 'wrote Application.ico, ApplicationLight.ico, rodaMenuDefault.png, rodaMenuBlack.png, rodaIcon.png, dialogIconRoda.png'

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
    $gw = [System.Drawing.Image]::FromFile((Join-Path $proj 'Resources\rodaMenuDefault.png')); $sg.DrawImage($gw, 10, 278, 76, 44); $gw.Dispose()
    $gb = [System.Drawing.Image]::FromFile((Join-Path $proj 'Resources\rodaMenuBlack.png')); $sg.DrawImage($gb, 390, 278, 76, 44); $gb.Dispose()
    $sg.Dispose(); $sb.Save($Sheet, [System.Drawing.Imaging.ImageFormat]::Png); $sb.Dispose()
    Write-Host "sheet: $Sheet"
}
