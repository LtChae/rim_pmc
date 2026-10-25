<#
.SYNOPSIS
  Build stack-count variants (1, 2, 3 ... copies) of a borderless item graphic, like vanilla's packaged survival meals.
  The first copy is the top of the stack and each copy under it peeks out below, like vanilla meals. Each copy gets
  its own dark outline, drawn bottom to top, so the outlines separate the copies. Output files are <Dest>_a.png,
  _b.png, ... (Graphic_StackCount sorts them by name).
  See docs/kb/14-art-style.md.

  -Counts      copies per variant, one file each (default 1,2,3)
  -Size        final square size in px (default 128)
  -Outline     outline width in final px (default 2.5; the art guide asks for 2-3)
  -OutlineColor  '#rrggbb'; default is a very dark shade of the art's average colour
  -OffsetX/-OffsetY  shift of each copy under the one above it (positive = right and down), as a fraction of the art's own width/height
               (default 0 / 0.16: straight down, an ordered stack)
  -Angles      rotation in degrees per copy, front copy first (default none; e.g. 0,-5,4 for a messy pile)
  -Padding     empty margin as a fraction of the canvas (default 0.04)
  -FitEach     scale every variant to fill the canvas. Default: the copies keep the same size in every variant,
               so the stack visibly grows
  -WholeOutline  one outline around the whole stack instead of one per copy, like vanilla's survival meal packs.
               The copies are separated by a thinner line in one flat, lighter shade, drawn only where a copy lies
               over the ones behind it
  -SeamWidth   with -WholeOutline: separator width in final px (default 1.5; 0 for none)
  -SeamShade   with -WholeOutline: separator colour as a factor of the art's average colour (default 0.55; the
               default outline is 0.22)
  -StripOutline  for art that already has its outline painted in: first remove near-black pixels (every channel at or
               below this level, e.g. 24) connected to the transparent background, with the antialiased rim inside
               them. Dark details inside are kept

.EXAMPLE
  make-stack-variants.ps1 art\ration_borderless.png mod\Common\Textures\PMC\Items\Ration\Ration
#>
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Dest,
    [int[]]$Counts = @(1, 2, 3),
    [int]$Size = 128,
    [double]$Outline = 2.5,
    [string]$OutlineColor = '',
    [double]$OffsetX = 0,
    [double]$OffsetY = 0.16,
    [double[]]$Angles = @(0),
    [double]$Padding = 0.04,
    [switch]$FitEach,
    [switch]$WholeOutline,
    [int]$StripOutline = -1,
    [double]$SeamWidth = 1.5,
    [double]$SeamShade = 0.55
)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class PmcStackVariants
{
    static byte[] Bytes(Bitmap b) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var a = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); return a;
    }
    static void Put(Bitmap b, byte[] a) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(a, 0, d.Scan0, a.Length); b.UnlockBits(d);
    }

    // Opaque bounds and a dark shade of the average opaque colour.
    public static Rectangle Analyse(Bitmap src, out Color dark) {
        var px = Bytes(src); int w = src.Width, h = src.Height;
        int x0 = w, y0 = h, x1 = -1, y1 = -1; double r = 0, g = 0, bl = 0, n = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = (y * w + x) * 4; int al = px[i + 3]; if (al < 8) continue;
            if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y;
            double f = al / 255.0; bl += px[i] * f; g += px[i + 1] * f; r += px[i + 2] * f; n += f;
        }
        if (x1 < 0) throw new Exception("Source image is fully transparent");
        dark = Color.FromArgb((int)(r / n * 0.22), (int)(g / n * 0.22), (int)(bl / n * 0.22));
        return Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
    }


    static int[] Neighbours(int i, int w, int h) {
        int x = i % w, y = i / w;
        return new[] { x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, y > 0 ? i - w : -1, y < h - 1 ? i + w : -1 };
    }

    // Removes an outline already painted into the art: near-black pixels connected to the transparent background,
    // the one-pixel antialiased rim just inside them, and any faint pixels outside the art. Dark details inside the
    // art are kept, because the fill only spreads through dark or see-through pixels from outside.
    public static int StripOutline(Bitmap src, int maxLevel) {
        var px = Bytes(src); int w = src.Width, h = src.Height, changed = 0;
        var gone = new bool[w * h]; var q = new System.Collections.Generic.Queue<int>();
        for (int i = 0; i < w * h; i++) if (px[i * 4 + 3] < 128) { gone[i] = true; q.Enqueue(i); }
        while (q.Count > 0) {
            int i = q.Dequeue();
            foreach (int j in Neighbours(i, w, h)) {
                if (j < 0 || gone[j]) continue;
                int p = j * 4; if (px[p + 3] == 255 && Math.Max(px[p], Math.Max(px[p + 1], px[p + 2])) > maxLevel) continue;
                gone[j] = true; q.Enqueue(j);
            }
        }
        var rim = new System.Collections.Generic.List<int>();
        for (int i = 0; i < w * h; i++) {
            if (gone[i]) continue;
            foreach (int j in Neighbours(i, w, h)) if (j >= 0 && gone[j] && px[j * 4 + 3] >= 128) { rim.Add(i); break; }
        }
        foreach (int i in rim) gone[i] = true;
        for (int i = 0; i < w * h; i++) if (gone[i] && px[i * 4 + 3] > 0) { px[i * 4 + 3] = 0; changed++; }
        Put(src, px); return changed;
    }
    // Copy k sits at (k*dx*w, k*dy*h) from the top (front) copy, rotated by angles[k], in source units.
    static Matrix Place(int k, Rectangle b, double dx, double dy, double[] angles) {
        var m = new Matrix();
        m.Translate((float)(k * dx * b.Width), (float)(k * dy * b.Height));
        m.Rotate((float)(k < angles.Length ? angles[k] : 0));
        return m;
    }

    public static RectangleF Extent(int n, Rectangle b, double dx, double dy, double[] angles) {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int k = 0; k < n; k++) {
            var pts = new[] { new PointF(-b.Width / 2f, -b.Height / 2f), new PointF(b.Width / 2f, -b.Height / 2f),
                              new PointF(b.Width / 2f, b.Height / 2f), new PointF(-b.Width / 2f, b.Height / 2f) };
            Place(k, b, dx, dy, angles).TransformPoints(pts);
            foreach (var p in pts) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
        }
        return RectangleF.FromLTRB(x0, y0, x1, y1);
    }

    // Antialiased disc dilation of the layer's alpha, filled with the outline colour.
    static Bitmap OutlineOf(Bitmap layer, double radius, Color c) {
        int w = layer.Width, h = layer.Height, r = (int)Math.Ceiling(radius + 1);
        var src = Bytes(layer); var dst = new byte[src.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            double best = 0;
            for (int oy = -r; oy <= r; oy++) {
                int yy = y + oy; if (yy < 0 || yy >= h) continue;
                for (int ox = -r; ox <= r; ox++) {
                    int xx = x + ox; if (xx < 0 || xx >= w) continue;
                    double a = src[(yy * w + xx) * 4 + 3]; if (a <= best) continue;
                    double cover = Math.Min(1, Math.Max(0, radius + 0.5 - Math.Sqrt(ox * ox + oy * oy)));
                    if (a * cover > best) best = a * cover;
                }
            }
            int i = (y * w + x) * 4;
            dst[i] = c.B; dst[i + 1] = c.G; dst[i + 2] = c.R; dst[i + 3] = (byte)Math.Round(best);
        }
        var o = new Bitmap(w, h, PixelFormat.Format32bppArgb); Put(o, dst); return o;
    }

    // Renders at 2x the final size, then downscales with premultiplied bicubic (no dark fringes).
    public static Bitmap Render(Bitmap src, Rectangle b, int n, int size, double scale, double outlineFinal, Color oc,
                                double dx, double dy, double[] angles, bool wholeOutline, double seamFinal, Color seamColor) {
        int wc = size * 2; double ow = outlineFinal * 2;
        var ext = Extent(n, b, dx, dy, angles);
        float cx = wc / 2f - (float)((ext.Left + ext.Width / 2) * scale), cy = wc / 2f - (float)((ext.Top + ext.Height / 2) * scale);
        var work = new Bitmap(wc, wc, PixelFormat.Format32bppPArgb);
        var behind = new byte[wc * wc]; // alpha of the copies drawn so far (the ones behind the current copy)
        using (var gw = Graphics.FromImage(work)) {
            gw.CompositingMode = CompositingMode.SourceOver; gw.CompositingQuality = CompositingQuality.HighQuality;
            for (int k = n - 1; k >= 0; k--) {
                using (var layer = new Bitmap(wc, wc, PixelFormat.Format32bppPArgb)) {
                    using (var g = Graphics.FromImage(layer)) {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.TranslateTransform(cx, cy); g.ScaleTransform((float)scale, (float)scale);
                        g.MultiplyTransform(Place(k, b, dx, dy, angles));
                        using (var attr = new ImageAttributes()) {
                            attr.SetWrapMode(WrapMode.Clamp);
                            g.DrawImage(src, new Rectangle(-b.Width / 2, -b.Height / 2, b.Width, b.Height), b.X, b.Y, b.Width, b.Height, GraphicsUnit.Pixel, attr);
                        }
                    }
                    using (var straight = layer.Clone(new Rectangle(0, 0, wc, wc), PixelFormat.Format32bppArgb)) {
                        if (!wholeOutline)
                            using (var outline = OutlineOf(straight, ow, oc))
                                gw.DrawImageUnscaled(outline, 0, 0);
                        else if (seamFinal > 0 && k < n - 1)
                            // Separator in one flat colour, only where this copy lies over the ones behind it,
                            // so it never doubles the outline round the outside of the stack
                            using (var seam = OutlineOf(straight, seamFinal * 2, seamColor)) {
                                var sp = Bytes(seam);
                                for (int i = 0; i < behind.Length; i++) sp[i * 4 + 3] = (byte)(sp[i * 4 + 3] * behind[i] / 255);
                                Put(seam, sp);
                                gw.DrawImageUnscaled(seam, 0, 0);
                            }
                        gw.DrawImageUnscaled(straight, 0, 0);
                        var lp = Bytes(straight);
                        for (int i = 0; i < behind.Length; i++) if (lp[i * 4 + 3] > behind[i]) behind[i] = lp[i * 4 + 3];
                    }
                }
            }
        }
        if (wholeOutline) {
            // One outline around the silhouette of the whole stack
            var outlined = new Bitmap(wc, wc, PixelFormat.Format32bppPArgb);
            using (var straight = work.Clone(new Rectangle(0, 0, wc, wc), PixelFormat.Format32bppArgb))
            using (var outline = OutlineOf(straight, ow, oc))
            using (var go = Graphics.FromImage(outlined)) {
                go.CompositingMode = CompositingMode.SourceOver; go.CompositingQuality = CompositingQuality.HighQuality;
                go.DrawImageUnscaled(outline, 0, 0);
                go.DrawImageUnscaled(straight, 0, 0);
            }
            work.Dispose(); work = outlined;
        }
        var dst = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(dst))
        using (var attr = new ImageAttributes()) {
            g.CompositingMode = CompositingMode.SourceCopy; g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            attr.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(work, new Rectangle(0, 0, size, size), 0, 0, wc, wc, GraphicsUnit.Pixel, attr);
        }
        work.Dispose();
        var outBmp = dst.Clone(new Rectangle(0, 0, size, size), PixelFormat.Format32bppArgb); dst.Dispose();
        return outBmp;
    }
}
'@

$srcPath = (Resolve-Path $Source).Path
$loaded = New-Object System.Drawing.Bitmap $srcPath
$src = $loaded.Clone((New-Object System.Drawing.Rectangle 0, 0, $loaded.Width, $loaded.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$loaded.Dispose()
if ($StripOutline -ge 0) { "Stripped $([PmcStackVariants]::StripOutline($src, $StripOutline)) px of painted outline" }
$dark = [System.Drawing.Color]::Black
$bounds = [PmcStackVariants]::Analyse($src, [ref]$dark)
# Separators: the same hue as the outline, lighter (Analyse darkens the average colour to 0.22)
$seam = [System.Drawing.Color]::FromArgb([int]($dark.R / 0.22 * $SeamShade), [int]($dark.G / 0.22 * $SeamShade), [int]($dark.B / 0.22 * $SeamShade))
if ($OutlineColor) { $dark = [System.Drawing.ColorTranslator]::FromHtml($OutlineColor) }

# Scale (source px -> 2x work px) that fits a layout inside the padded canvas, outline included
$work = $Size * 2
function Get-FitScale([int]$n) {
    $e = [PmcStackVariants]::Extent($n, $bounds, $OffsetX, $OffsetY, $Angles)
    $room = $work * (1 - 2 * $Padding) - 2 * ($Outline * 2 + 1)
    [math]::Min($room / $e.Width, $room / $e.Height)
}
$maxN = ($Counts | Measure-Object -Maximum).Maximum
$sharedScale = Get-FitScale $maxN

$destFull = if ([System.IO.Path]::IsPathRooted($Dest)) { [System.IO.Path]::GetFullPath($Dest) } else { [System.IO.Path]::GetFullPath((Join-Path (Get-Location) $Dest)) }
New-Item -ItemType Directory -Force (Split-Path $destFull) | Out-Null
$letters = 'abcdefghijklmnopqrstuvwxyz'
for ($i = 0; $i -lt $Counts.Count; $i++) {
    $n = $Counts[$i]
    $scale = if ($FitEach) { Get-FitScale $n } else { $sharedScale }
    $bmp = [PmcStackVariants]::Render($src, $bounds, $n, $Size, $scale, $Outline, $dark, $OffsetX, $OffsetY, $Angles, $WholeOutline.IsPresent, $SeamWidth, $seam)
    $file = "${destFull}_$($letters[$i]).png"
    $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    "$n cop$(if ($n -eq 1) {'y'} else {'ies'}) -> $file (${Size}x${Size})"
}
"Outline colour: #{0:x2}{1:x2}{2:x2}" -f $dark.R, $dark.G, $dark.B
if ($WholeOutline -and $SeamWidth -gt 0) { "Separator colour: #{0:x2}{1:x2}{2:x2}, {3} px" -f $seam.R, $seam.G, $seam.B, $SeamWidth }
$src.Dispose()
