<#
.SYNOPSIS
  Detect material in our mod that is copied from installed mods (local + workshop) or vanilla.

  Text : every 8-word run (normalized) from our XML text nodes (descriptions, labels, letters, keyed strings...)
         is compared with text in all other mods' XML. Matches against mods are HITs; against vanilla, INFO.
  Code : our C# lines (>= 50 chars, whitespace-normalized, excluding using/namespace/comments) vs. other mods' .cs files.
  Files: textures/sounds byte-identical to any file in other mods (size, then SHA256).

  Justified matches can be whitelisted in tools\originality-allow.txt (one phrase per line; a HIT is ignored
  if its normalized phrase contains a normalized allow-line).

.EXAMPLE
  originality-check.ps1               # full scan: vanilla + local mods + workshop mods
  originality-check.ps1 -LocalOnly    # vanilla + RimWorld\Mods only
  originality-check.ps1 -SkipFiles    # skip texture/sound hashing
#>
param([switch]$LocalOnly, [switch]$SkipFiles, [int]$Shingle = 8, [string]$ModPath = '', [string]$SrcPath = '')
. "$PSScriptRoot\_common.ps1"

if ($ModPath) { $ModDir = $ModPath }
if (-not (Test-Path $ModDir)) { throw "No mod at $ModDir" }
$srcDir = Join-Path $RepoRoot 'src'
if ($SrcPath) { $srcDir = $SrcPath }

if (-not ('OrigScan' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

public static class OrigScan
{
    static readonly Regex TextRx = new Regex(">([^<>]{20,})<", RegexOptions.Compiled);
    static readonly Regex Braces = new Regex(@"\{[^}]*\}", RegexOptions.Compiled);
    static readonly Regex NonAlnum = new Regex("[^a-z0-9 ]", RegexOptions.Compiled);
    static readonly Regex Ws = new Regex(@"\s+", RegexOptions.Compiled);
    static readonly Regex CodeSkip = new Regex(@"^(using |namespace |\[assembly|//|/\*|\*)", RegexOptions.Compiled);

    public static string Normalize(string s)
    {
        s = s.ToLowerInvariant().Replace("\\n", " ");
        s = Braces.Replace(s, " ");
        s = NonAlnum.Replace(s, " ");
        return Ws.Replace(s, " ").Trim();
    }

    public static string NormalizeCode(string l) { return Ws.Replace(l.Trim(), " "); }

    public static bool IsCodeCandidate(string c) { return c.Length >= 50 && !CodeSkip.IsMatch(c); }

    public static List<string> Shingles(string norm, int k)
    {
        var w = norm.Split(' ');
        var r = new List<string>();
        for (int i = 0; i + k <= w.Length; i++) r.Add(string.Join(" ", w, i, k));
        return r;
    }

    public static IEnumerable<string> Files(string root, string pattern)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string dir = stack.Pop();
            string[] files = null, dirs = null;
            try { files = Directory.GetFiles(dir, pattern); dirs = Directory.GetDirectories(dir); } catch { continue; }
            foreach (var f in files) yield return f;
            foreach (var d in dirs) stack.Push(d);
        }
    }

    // ours: shingle -> our file.  minLen: ignore their text nodes shorter than this (normalized)
    // returns rows: [ourFile, shingle, theirFile]; at most one row per (their text node)
    public static List<string[]> ScanText(string root, Dictionary<string, string> ours, int k, int minLen)
    {
        var res = new List<string[]>();
        foreach (var f in Files(root, "*.xml"))
        {
            string raw;
            try { raw = File.ReadAllText(f); } catch { continue; }
            foreach (Match m in TextRx.Matches(raw))
            {
                string n = Normalize(m.Groups[1].Value);
                if (n.Length < minLen) continue;
                foreach (var s in Shingles(n, k))
                {
                    string of;
                    if (ours.TryGetValue(s, out of)) { res.Add(new[] { of, s, f }); break; }
                }
            }
        }
        return res;
    }

    public static List<string[]> ScanCode(string root, Dictionary<string, string> ours)
    {
        var res = new List<string[]>();
        foreach (var f in Files(root, "*.cs"))
        {
            string[] lines;
            try { lines = File.ReadAllLines(f); } catch { continue; }
            foreach (var l in lines)
            {
                string c = NormalizeCode(l);
                string of;
                if (c.Length >= 50 && ours.TryGetValue(c, out of)) res.Add(new[] { of, c, f });
            }
        }
        return res;
    }

    public static List<string> FilesWithSizes(string root, HashSet<long> sizes, string[] exts)
    {
        var res = new List<string>();
        foreach (var ext in exts)
            foreach (var f in Files(root, "*" + ext))
            {
                try { if (sizes.Contains(new FileInfo(f).Length)) res.Add(f); } catch { }
            }
        return res;
    }
}
'@
}

$allow = @()
$allowFile = Join-Path $PSScriptRoot 'originality-allow.txt'
if (Test-Path $allowFile) { $allow = @(Get-Content $allowFile | Where-Object { $_ -and -not $_.StartsWith('#') } | ForEach-Object { [OrigScan]::Normalize($_) }) }
function IsAllowed([string]$phrase) { foreach ($a in $allow) { if ($a -and $phrase.Contains($a)) { return $true } }; return $false }

# ---------- our corpus ----------
$ourShingles = New-Object 'System.Collections.Generic.Dictionary[string,string]'
$textRx = [regex]'>([^<>]{20,})<'
foreach ($f in [OrigScan]::Files($ModDir, '*.xml')) {
    $raw = [System.IO.File]::ReadAllText($f)
    foreach ($m in $textRx.Matches($raw)) {
        foreach ($s in [OrigScan]::Shingles([OrigScan]::Normalize($m.Groups[1].Value), $Shingle)) {
            if (-not $ourShingles.ContainsKey($s)) { $ourShingles[$s] = (Get-RelPath $f) }
        }
    }
}
$ourCode = New-Object 'System.Collections.Generic.Dictionary[string,string]'
if (Test-Path $srcDir) {
    foreach ($f in [OrigScan]::Files($srcDir, '*.cs')) {
        if ($f -match '[\\/](obj|bin)[\\/]') { continue }
        foreach ($l in [System.IO.File]::ReadAllLines($f)) {
            $c = [OrigScan]::NormalizeCode($l)
            if ([OrigScan]::IsCodeCandidate($c)) { $ourCode[$c] = (Get-RelPath $f) }
        }
    }
}
$assetExts = [string[]]@('.png', '.jpg', '.jpeg', '.psd', '.dds', '.ogg', '.wav', '.mp3')
$ourFiles = @()
if (-not $SkipFiles) { foreach ($e in $assetExts) { $ourFiles += @([OrigScan]::Files($ModDir, "*$e")) } }
Write-Host ("Our mod: {0} text shingles, {1} code lines, {2} asset files" -f $ourShingles.Count, $ourCode.Count, $ourFiles.Count) -ForegroundColor DarkGray
if ($ourShingles.Count -eq 0 -and $ourCode.Count -eq 0 -and $ourFiles.Count -eq 0) { Write-Host 'Nothing to compare yet.'; exit 0 }

$ourHashes = @{}
$sizes = New-Object 'System.Collections.Generic.HashSet[long]'
foreach ($f in $ourFiles) { [void]$sizes.Add((Get-Item $f).Length); $ourHashes[(Get-FileHash $f -Algorithm SHA256).Hash] = $f }

# ---------- sources ----------
$sources = @()
foreach ($r in Get-VanillaDefRoots) { $sources += [pscustomobject]@{ Kind = 'vanilla'; Name = "Vanilla $($r.Label)"; Path = (Split-Path $r.Path -Parent) } }
$modRoots = @(Get-InstalledModRoots)
if ($LocalOnly) { $modRoots = @($modRoots | Where-Object { $_.FullName.StartsWith($LocalModsDir, [StringComparison]::OrdinalIgnoreCase) }) }
foreach ($m in $modRoots) { $sources += [pscustomobject]@{ Kind = 'mod'; Name = (Get-ModDisplayName $m.FullName); Path = $m.FullName } }

$hits = 0; $infos = 0
$reported = @{}
$i = 0
foreach ($src in $sources) {
    $i++
    Write-Progress -Activity 'originality-check' -Status $src.Name -PercentComplete (100 * $i / $sources.Count)
    $level = 'HIT'; if ($src.Kind -eq 'vanilla') { $level = 'INFO' }

    if ($ourShingles.Count -gt 0) {
        foreach ($row in [OrigScan]::ScanText($src.Path, $ourShingles, $Shingle, 40)) {
            $key = "$level|$($row[0])|$($src.Name)"
            if ($reported.ContainsKey($key) -or (IsAllowed $row[1])) { continue }
            $reported[$key] = $true
            if ($level -eq 'HIT') { $hits++ } else { $infos++ }
            Write-Finding $level $row[0] ("text matches {0}: '...{1}...' ({2})" -f $src.Name, $row[1], $row[2])
        }
    }
    if ($ourCode.Count -gt 0 -and $src.Kind -eq 'mod') {
        foreach ($row in [OrigScan]::ScanCode($src.Path, $ourCode)) {
            $key = "CODE|$($row[1])|$($src.Name)"
            if ($reported.ContainsKey($key) -or (IsAllowed ([OrigScan]::Normalize($row[1])))) { continue }
            $reported[$key] = $true; $hits++
            Write-Finding 'HIT' $row[0] ("code line matches {0}: '{1}' ({2})" -f $src.Name, $row[1], $row[2])
        }
    }
    if ($sizes.Count -gt 0) {
        foreach ($f in [OrigScan]::FilesWithSizes($src.Path, $sizes, $assetExts)) {
            $h = (Get-FileHash $f -Algorithm SHA256).Hash
            if ($ourHashes.ContainsKey($h)) {
                $hits++
                Write-Finding 'HIT' (Get-RelPath $ourHashes[$h]) ("identical file in {0}: {1}" -f $src.Name, $f)
            }
        }
    }
}
Write-Progress -Activity 'originality-check' -Completed
Write-Host ''
$col = 'Green'; if ($hits -gt 0) { $col = 'Red' }
Write-Host ("originality-check: {0} HIT(s) vs mods, {1} INFO match(es) vs vanilla, {2} sources scanned" -f $hits, $infos, $sources.Count) -ForegroundColor $col
Write-Host 'Note: other mods'' compiled DLLs are not compared; only shipped .cs sources.' -ForegroundColor DarkGray
if ($hits -gt 0) { exit 1 } else { exit 0 }
