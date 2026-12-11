<#
.SYNOPSIS
  Renders the Workshop preview image (About/Preview.png): the company emblem, the mod name and a tagline.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-preview.ps1 -Tagline "Sign here."
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-preview.ps1 -Tagline "Sign here." -Out C:\temp\p.png
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-preview.ps1 -Tagline "Three hots and a cot.\nTerms and conditions apply."
#>
param(
    [Parameter(Mandatory)] [string] $Tagline,
    [string] $Title = 'RIM PMC',
    [string] $Icon,
    [string] $Out,
    [int] $Width = 1280,
    [int] $Height = 518
)
$ErrorActionPreference = 'Stop'
# PowerShell 5.1 leaves $PSScriptRoot empty in param defaults, so resolve the defaults here.
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Icon) { $Icon = Join-Path $root '..\art\divided-square.png' }
if (-not $Out)  { $Out  = Join-Path $root '..\mod\About\Preview.png' }
# A literal \n in the tagline forces a line break (hard to pass a real newline through -File).
$Tagline = $Tagline.Replace('\n', "`n")
Add-Type -AssemblyName System.Drawing

# Palette: drab green company colour (PMC_Faction.xml, 0.36/0.40/0.26), darkened for the field; khaki accents.
$bgTop    = [System.Drawing.Color]::FromArgb(255, 58, 64, 42)
$bgBottom = [System.Drawing.Color]::FromArgb(255, 34, 38, 25)
$khaki    = [System.Drawing.Color]::FromArgb(255, 196, 180, 132)
$text     = [System.Drawing.Color]::FromArgb(255, 232, 226, 204)
$muted    = [System.Drawing.Color]::FromArgb(255, 170, 168, 140)

$bmp = New-Object System.Drawing.Bitmap $Width, $Height, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.InterpolationMode = 'HighQualityBicubic'
$g.TextRenderingHint = 'AntiAliasGridFit'

# Background gradient plus a faint diagonal hazard band along the bottom edge.
$rect = New-Object System.Drawing.Rectangle 0, 0, $Width, $Height
$grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $bgTop, $bgBottom, 90
$g.FillRectangle($grad, $rect)
$stripe = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(28, $khaki))
for ($x = -40; $x -lt $Width + 40; $x += 36) {
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF $x, $Height),
        (New-Object System.Drawing.PointF ($x + 18), $Height),
        (New-Object System.Drawing.PointF ($x + 32), ($Height - 14)),
        (New-Object System.Drawing.PointF ($x + 14), ($Height - 14)))
    $g.FillPolygon($stripe, $pts)
}

# Emblem: the white-on-transparent icon recoloured to khaki through a colour matrix.
$iconSize = 300
$iconX = 110
$iconY = [int](($Height - $iconSize) / 2)
$src = [System.Drawing.Image]::FromFile((Resolve-Path $Icon))
$cm = New-Object System.Drawing.Imaging.ColorMatrix
$cm.Matrix00 = $khaki.R / 255; $cm.Matrix11 = $khaki.G / 255; $cm.Matrix22 = $khaki.B / 255
$cm.Matrix33 = 1; $cm.Matrix44 = 1
$ia = New-Object System.Drawing.Imaging.ImageAttributes
$ia.SetColorMatrix($cm)
$g.DrawImage($src, (New-Object System.Drawing.Rectangle $iconX, $iconY, $iconSize, $iconSize), 0, 0, $src.Width, $src.Height, 'Pixel', $ia)
$src.Dispose()

# Divider between emblem and text.
$lineX = $iconX + $iconSize + 60
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(120, $khaki)), 3
$g.DrawLine($pen, $lineX, ($iconY + 20), $lineX, ($iconY + $iconSize - 20))

# Title and tagline, vertically centred as a block. Tagline wraps inside the text column.
$textX = $lineX + 50
$colW = $Width - $textX - 70
$titleFont = New-Object System.Drawing.Font 'Bahnschrift SemiBold Condensed', 120, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$tagSize = 44
do {
    $tagFont = New-Object System.Drawing.Font 'Bahnschrift Light SemiCondensed', $tagSize, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
    $tagBox = $g.MeasureString($Tagline, $tagFont, $colW)
    $tagSize -= 2
} while ($tagBox.Height -gt 120 -and $tagSize -gt 24)
$titleBox = $g.MeasureString($Title, $titleFont)
$gap = 6
$blockH = $titleBox.Height + $gap + $tagBox.Height
$top = ($Height - $blockH) / 2
$g.DrawString($Title, $titleFont, (New-Object System.Drawing.SolidBrush $text), $textX - 8, $top)
$tagRect = New-Object System.Drawing.RectangleF $textX, ($top + $titleBox.Height + $gap), $colW, ($tagBox.Height + 4)
$g.DrawString($Tagline, $tagFont, (New-Object System.Drawing.SolidBrush $muted), $tagRect)

$g.Dispose()
$outFull = [System.IO.Path]::GetFullPath($Out)
$bmp.Save($outFull, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
"Wrote $outFull ($Width x $Height, $([math]::Round((Get-Item $outFull).Length / 1KB)) KB)"
