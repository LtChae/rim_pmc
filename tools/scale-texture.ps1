<#
.SYNOPSIS
  Downscale a painted source PNG (art/) to its in-game size and write it into the mod's Textures folder.
  Resamples with premultiplied alpha so transparent edges don't pick up dark fringes. See docs/kb/14-art-style.md.

  -AlphaPower raises every pixel's alpha (0-1) to that power, fading the faint parts much more than the strong ones.
  Use it to derive a "hot core" layer from a glow texture: only its brightest parts survive.

  -FlipX mirrors the result left to right. Rotating buildings name textures by rotation, and a building that faces
  its interaction cell faces west at East, so a side view painted facing east is flipped for _east.

.EXAMPLE
  scale-texture.ps1 art\company_colors.png mod\Common\Textures\PMC\Buildings\UnitColors.png -Scale 0.5
  scale-texture.ps1 art\scrip_a.png mod\Common\Textures\PMC\Items\Scrip\Scrip_a.png -Width 128 -Height 128
  scale-texture.ps1 art\company_colors_glow.png mod\Common\Textures\PMC\Buildings\UnitColors_GlowCore.png -Scale 0.5 -AlphaPower 3
#>
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Dest,
    [double]$Scale = 0,
    [int]$Width = 0,
    [int]$Height = 0,
    [double]$AlphaPower = 0,
    [switch]$FlipX
)
Add-Type -AssemblyName System.Drawing

$src = New-Object System.Drawing.Bitmap (Resolve-Path $Source).Path
if ($Scale -gt 0) { $Width = [int][math]::Round($src.Width * $Scale); $Height = [int][math]::Round($src.Height * $Scale) }
if ($Width -le 0 -or $Height -le 0) { throw 'Give -Scale or both -Width and -Height' }
if ($Width % 4 -or $Height % 4) { Write-Warning "Size ${Width}x${Height} is not a multiple of 4" }
if ([math]::Abs($src.Width / $src.Height - $Width / $Height) -gt 0.01) { Write-Warning 'Aspect ratio changes; the image will be stretched' }

$dst = New-Object System.Drawing.Bitmap $Width, $Height, ([System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
$g = [System.Drawing.Graphics]::FromImage($dst)
$g.CompositingMode = 'SourceCopy'
$g.CompositingQuality = 'HighQuality'
$g.InterpolationMode = 'HighQualityBicubic'
$g.PixelOffsetMode = 'HighQuality'
$attr = New-Object System.Drawing.Imaging.ImageAttributes
$attr.SetWrapMode('TileFlipXY')   # stops the bicubic kernel from sampling outside the image at the borders
$g.DrawImage($src, (New-Object System.Drawing.Rectangle 0, 0, $Width, $Height), 0, 0, $src.Width, $src.Height, 'Pixel', $attr)
$g.Dispose()

# Save as straight-alpha 32-bit PNG (what RimWorld expects)
$out = $dst.Clone((New-Object System.Drawing.Rectangle 0, 0, $Width, $Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
if ($AlphaPower -gt 0) {
    for ($y = 0; $y -lt $Height; $y++) {
        for ($x = 0; $x -lt $Width; $x++) {
            $c = $out.GetPixel($x, $y)
            if ($c.A -eq 0) { continue }
            $a = [int][math]::Round([math]::Pow($c.A / 255.0, $AlphaPower) * 255)
            $out.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($a, $c.R, $c.G, $c.B))
        }
    }
}
if ($FlipX) { $out.RotateFlip([System.Drawing.RotateFlipType]::RotateNoneFlipX) }
$destFull = if ([System.IO.Path]::IsPathRooted($Dest)) { [System.IO.Path]::GetFullPath($Dest) } else { [System.IO.Path]::GetFullPath((Join-Path (Get-Location) $Dest)) }
New-Item -ItemType Directory -Force (Split-Path $destFull) | Out-Null
$out.Save($destFull, [System.Drawing.Imaging.ImageFormat]::Png)
"$Source ($($src.Width)x$($src.Height)) -> $Dest (${Width}x${Height})"
$out.Dispose(); $dst.Dispose(); $src.Dispose()
