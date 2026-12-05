<#
.SYNOPSIS
  Static checks for the mod before launching RimWorld. Exit code 1 if any ERROR.

  Checks: About.xml fields + packageId rules, XML well-formedness, Defs root/defName rules, duplicate defNames,
  collisions with vanilla defNames, label characters, ParentName resolution (mod + vanilla), defName prefix,
  texture paths that should exist in the mod, Patch file structure and xpath style, language file encoding,
  forbidden DLLs in Assemblies.

.EXAMPLE
  validate.ps1                  # validates .\mod using tools\project.psd1 (Prefix etc.)
  validate.ps1 -ModPath X -Prefix PMC_
#>
param(
    [string]$ModPath = '',
    [string]$Prefix = ''
)
. "$PSScriptRoot\_common.ps1"
if (-not $ModPath) { $ModPath = $ModDir }
if (-not $Prefix) { $Prefix = $Project.Prefix }
if (-not (Test-Path $ModPath)) { Write-Finding 'ERROR' '' "Mod folder not found: $ModPath (scaffold it with the rimworld-new-mod skill)"; exit 1 }
$ModPath = (Resolve-Path $ModPath).Path

$script:errors = 0; $script:warns = 0
function Err($where, $msg) { $script:errors++; Write-Finding 'ERROR' $where $msg }
function Warn($where, $msg) { $script:warns++; Write-Finding 'WARN' $where $msg }
function Info($where, $msg) { Write-Finding 'INFO' $where $msg }
function Rel($p) { Get-RelPath $p $ModPath }

# ---------- About.xml ----------
$aboutPath = Join-Path $ModPath 'About\About.xml'
$packageId = ''
if (-not (Test-Path $aboutPath)) { Err 'About' 'About/About.xml missing' }
else {
    try {
        $about = (Read-XmlFile $aboutPath).ModMetaData
        if (-not $about) { Err 'About.xml' 'root element must be <ModMetaData>' }
        else {
            if (-not $about.name) { Err 'About.xml' '<name> missing' }
            $packageId = [string]$about.packageId
            if (-not $packageId) { Err 'About.xml' '<packageId> missing' }
            else {
                if ($packageId -notmatch '^[A-Za-z0-9]+(\.[A-Za-z0-9]+)+$') { Err 'About.xml' "packageId '$packageId' must be alphanumeric segments separated by single dots (at least one dot)" }
                if ($packageId.Length -gt 60) { Err 'About.xml' 'packageId longer than 60 chars' }
                if ($packageId -match '(?i)ludeon') { Err 'About.xml' 'packageId may not contain "Ludeon"' }
            }
            $versions = @($about.supportedVersions.li)
            if ($versions.Count -eq 0) { Err 'About.xml' '<supportedVersions> missing or empty' }
            elseif ($versions -notcontains '1.7') { Warn 'About.xml' 'supportedVersions does not include 1.7' }
            if (-not $about.description) { Warn 'About.xml' '<description> empty' }
            if (-not (Test-Path (Join-Path $ModPath 'About\Preview.png'))) { Info 'About' 'no About/Preview.png yet (needed before publishing)' }
        }
    } catch { Err 'About.xml' "XML parse error: $($_.Exception.Message)" }
}

# ---------- collect XML files ----------
$allXml = Get-ChildItem $ModPath -Recurse -Filter *.xml -File
$parsed = @{}
foreach ($f in $allXml) {
    try { $parsed[$f.FullName] = Read-XmlFile $f.FullName }
    catch { Err (Rel $f.FullName) "XML parse error: $($_.Exception.Message)" }
}
function Under([System.IO.FileInfo]$f, [string]$folder) { return ($f.FullName -split '[\\/]') -contains $folder }
function IsConditional([string]$path) { return $path -match '[\\/](Compat|Mods)[\\/]' }

$defFiles   = $allXml | Where-Object { (Under $_ 'Defs') -and $parsed.ContainsKey($_.FullName) }
$patchFiles = $allXml | Where-Object { (Under $_ 'Patches') -and $parsed.ContainsKey($_.FullName) }
$langFiles  = Get-ChildItem $ModPath -Recurse -File -Include *.xml, *.txt | Where-Object { Under $_ 'Languages' }

# ---------- vanilla index (Name attrs and defNames) ----------
$vanillaNames = New-Object 'System.Collections.Generic.HashSet[string]'
$vanillaDefs = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($r in Get-VanillaDefRoots) {
    $hits = Get-ChildItem $r.Path -Recurse -Filter *.xml -File | Select-String -Pattern '<(\w+)[^>]*\sName="([^"]+)"', '<defName>([^<]+)</defName>' -AllMatches
    foreach ($h in $hits) {
        foreach ($m in $h.Matches) {
            if ($m.Groups.Count -ge 3 -and $m.Groups[2].Success) { [void]$vanillaNames.Add($m.Groups[2].Value) }
            else { [void]$vanillaDefs.Add($m.Groups[1].Value) }
        }
    }
}

# ---------- Defs ----------
$modNames = @{}       # Name attr -> file
$defKeys = @{}        # "Type|defName" -> file
$texRefs = New-Object System.Collections.Generic.List[object]
foreach ($f in $defFiles) {
    $doc = $parsed[$f.FullName]; $rel = Rel $f.FullName
    if ($doc.DocumentElement.Name -ne 'Defs') { Err $rel "root element is <$($doc.DocumentElement.Name)>, expected <Defs>"; continue }
    foreach ($node in $doc.DocumentElement.ChildNodes) {
        if ($node.NodeType -ne 'Element') { continue }
        $name = $node.GetAttribute('Name')
        if ($name) {
            if ($modNames.ContainsKey($name)) { Err $rel "duplicate abstract Name '$name' (also in $($modNames[$name]))" } else { $modNames[$name] = $rel }
            if ($vanillaNames.Contains($name)) { Warn $rel "Name '$name' collides with a vanilla Name attribute" }
        }
    }
}
foreach ($f in $defFiles) {
    $doc = $parsed[$f.FullName]; $rel = Rel $f.FullName
    if ($doc.DocumentElement.Name -ne 'Defs') { continue }
    $cond = IsConditional $f.FullName
    foreach ($node in $doc.DocumentElement.ChildNodes) {
        if ($node.NodeType -ne 'Element') { continue }
        $type = $node.Name
        $abstract = $node.GetAttribute('Abstract') -eq 'True'
        $dn = $node.SelectSingleNode('defName')
        $parent = $node.GetAttribute('ParentName')
        $id = $node.GetAttribute('Name'); if ($dn) { $id = $dn.InnerText }
        $where = "$rel <$type $id>"
        if (-not $abstract) {
            if (-not $dn -or -not $dn.InnerText) { Err $where 'non-abstract def without <defName>' }
            else {
                $d = $dn.InnerText
                if ($d -notmatch '^[A-Za-z0-9_\-]+$') { Err $where "defName '$d' has illegal characters (allowed: letters, digits, _ and -)" }
                $key = "$type|$d"
                if ($defKeys.ContainsKey($key)) { Err $where "duplicate $type defName '$d' (also in $($defKeys[$key]))" } else { $defKeys[$key] = $rel }
                if ($vanillaDefs.Contains($d)) { Warn $where "defName '$d' also exists in vanilla: this REPLACES the vanilla def. Patch instead, or rename" }
                if ($Prefix -and -not $d.StartsWith($Prefix)) { Warn $where "defName '$d' lacks project prefix '$Prefix'" }
            }
        }
        if ($parent -and -not $modNames.ContainsKey($parent) -and -not $vanillaNames.Contains($parent)) {
            if ($cond) { Info $where "ParentName '$parent' not in mod/vanilla (ok if it comes from the compat target mod)" }
            else { Err $where "ParentName '$parent' not found in this mod or vanilla" }
        }
        $label = $node.SelectSingleNode('label')
        if ($label -and $label.InnerText -match '[\[\]\{\}]') { Err $where 'label contains [ ] { } characters' }
        foreach ($t in $node.SelectNodes('.//texPath | .//wornGraphicPath | .//iconPath | .//uiIconPath')) {
            $texRefs.Add([pscustomobject]@{ Where = $where; Path = $t.InnerText.Trim(); Kind = $t.Name; Cond = $cond })
        }
    }
}

# ---------- Textures ----------
$texRoots = Get-ChildItem $ModPath -Recurse -Directory -Filter Textures
$texFiles = @{}
foreach ($tr in $texRoots) {
    foreach ($tf in (Get-ChildItem $tr.FullName -Recurse -File)) {
        $relTex = $tf.FullName.Substring($tr.FullName.Length + 1).Replace('\', '/')
        $texFiles[$relTex.ToLowerInvariant()] = $true
        if ($tf.Extension -eq '.png') {
            try {
                $fs = [System.IO.File]::OpenRead($tf.FullName); $br = New-Object System.IO.BinaryReader($fs)
                $null = $br.ReadBytes(16); $wb = $br.ReadBytes(4); $hb = $br.ReadBytes(4); $fs.Close()
                [array]::Reverse($wb); [array]::Reverse($hb)
                $w = [BitConverter]::ToInt32($wb, 0); $h = [BitConverter]::ToInt32($hb, 0)
                if (($w % 4) -ne 0 -or ($h % 4) -ne 0) { Warn (Rel $tf.FullName) "texture ${w}x${h} is not a multiple of 4 (cannot be compressed)" }
            } catch {}
        }
    }
}
$ourTexPrefix = ''
if ($Prefix) { $ourTexPrefix = $Prefix.TrimEnd('_').ToLowerInvariant() + '/' }
foreach ($r in $texRefs) {
    $p = $r.Path.Replace('\', '/').ToLowerInvariant()
    $exists = $false
    foreach ($k in $texFiles.Keys) {
        if ($k -like "$p.*" -or $k -like "${p}_*" -or $k.StartsWith("$p/")) { $exists = $true; break }
    }
    if (-not $exists) {
        if ($ourTexPrefix -and $p.StartsWith($ourTexPrefix)) { Err $r.Where "$($r.Kind) '$($r.Path)' not found under any Textures/ folder" }
        else { Info $r.Where "$($r.Kind) '$($r.Path)' not in mod; assumed vanilla/other mod path" }
    }
}

# ---------- Patches ----------
foreach ($f in $patchFiles) {
    $doc = $parsed[$f.FullName]; $rel = Rel $f.FullName
    if ($doc.DocumentElement.Name -ne 'Patch') { Err $rel "root element is <$($doc.DocumentElement.Name)>, expected <Patch>"; continue }
    foreach ($op in $doc.DocumentElement.ChildNodes) {
        if ($op.NodeType -ne 'Element') { continue }
        if ($op.Name -ne 'Operation') { Err $rel "unexpected <$($op.Name)> in patch (expected <Operation>)"; continue }
        if (-not $op.GetAttribute('Class')) { Err $rel '<Operation> without Class attribute' }
        if ($op.GetAttribute('MayRequire')) { Warn $rel 'MayRequire is ignored on top-level <Operation>; use PatchOperationFindMod or a LoadFolders condition' }
    }
    foreach ($xp in $doc.SelectNodes('//xpath')) {
        $x = $xp.InnerText.Trim()
        if ($x.StartsWith('//')) { Warn $rel "xpath '$x' starts with // (slow on big mod lists). Start with Defs/..." }
        elseif (-not $x.StartsWith('Defs') -and -not $x.StartsWith('/Defs')) { Info $rel "xpath '$x' does not start with Defs/" }
    }
}

# ---------- Languages ----------
$utf8Strict = New-Object System.Text.UTF8Encoding($false, $true)
foreach ($lf in $langFiles) {
    try { $null = $utf8Strict.GetString([System.IO.File]::ReadAllBytes($lf.FullName)) }
    catch { Err (Rel $lf.FullName) 'not valid UTF-8' }
    if ($lf.Extension -eq '.xml' -and $parsed.ContainsKey($lf.FullName)) {
        $root = $parsed[$lf.FullName].DocumentElement.Name
        if ($root -ne 'LanguageData') { Err (Rel $lf.FullName) "root element is <$root>, expected <LanguageData>" }
        elseif ($Prefix -and (Under $lf 'Keyed')) {
            foreach ($k in $parsed[$lf.FullName].DocumentElement.ChildNodes) {
                if ($k.NodeType -eq 'Element' -and -not $k.Name.StartsWith($Prefix)) { Warn (Rel $lf.FullName) "keyed string '$($k.Name)' lacks prefix '$Prefix'" }
            }
        }
    }
}

# ---------- Assemblies ----------
foreach ($dll in (Get-ChildItem $ModPath -Recurse -Filter *.dll -File)) {
    if ($dll.Name -in @('0Harmony.dll', 'Assembly-CSharp.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll', 'HarmonyMod.dll', 'UnityStubs.dll', 'Waylith.dll', 'RimWorld.dll')) {
        Err (Rel $dll.FullName) 'game/Harmony DLL must not be shipped in the mod'
    }
}
foreach ($junk in (Get-ChildItem $ModPath -Recurse -File -Include *.pdb, *.psd, *.kra, *.xcf, *.blend, *.log -ErrorAction SilentlyContinue)) {
    Info (Rel $junk.FullName) 'dev file inside mod/ (exclude before publishing)'
}

Write-Host ''
$col = 'Green'; if ($script:errors -gt 0) { $col = 'Red' } elseif ($script:warns -gt 0) { $col = 'Yellow' }
Write-Host ("validate: {0} error(s), {1} warning(s), {2} def(s), {3} patch file(s)" -f $script:errors, $script:warns, $defKeys.Count, @($patchFiles).Count) -ForegroundColor $col
if ($script:errors -gt 0) { exit 1 } else { exit 0 }
