<#
.SYNOPSIS
  Find RimWorld defs by defName or abstract Name in vanilla data (Core + DLCs), optionally in our mod or installed mods.

.EXAMPLE
  find-def.ps1 Gun_AssaultRifle                 # list where it is defined
  find-def.ps1 Gun_AssaultRifle -Full           # print the def XML
  find-def.ps1 Gun_AssaultRifle -Chain          # print the def plus its whole ParentName chain
  find-def.ps1 "Gun_*"                          # wildcard: list matching defNames / Names
  find-def.ps1 Mercenary_Gunner -Type PawnKindDef
  find-def.ps1 PMC_* -Ours                      # include our mod
  find-def.ps1 Apparel_FlakVest -Mods           # also search local + workshop mods (slow; for learning only)
  find-def.ps1 x -Rebuild                       # force rebuild of the vanilla index

  Vanilla lookups use a cached index at .reference\def-index.tsv (rebuilt automatically when the game version changes).
#>
param(
    [Parameter(Mandatory = $true, Position = 0)][string]$Name,
    [string]$Type = '',
    [switch]$Full,
    [switch]$Chain,
    [switch]$Mods,
    [switch]$Ours,
    [switch]$Rebuild
)
. "$PSScriptRoot\_common.ps1"

$scanPattern = '<defName>([^<]+)</defName>|\sName="([^"]+)"'

function Get-Entries([string]$Label, [string]$Path) {
    $files = Get-ChildItem $Path -Recurse -Filter *.xml -File -ErrorAction SilentlyContinue
    if (-not $files) { return @() }
    $files | Select-String -Pattern $scanPattern -AllMatches -ErrorAction SilentlyContinue | ForEach-Object {
        $line = $_
        foreach ($m in $line.Matches) {
            $n = $m.Groups[1].Value
            if (-not $n) { $n = $m.Groups[2].Value }
            [pscustomobject]@{ Label = $Label; Name = $n.Trim(); File = $line.Path; Line = $line.LineNumber }
        }
    }
}

# ---- vanilla index (cached) ----
$indexFile = Join-Path $ReferenceDir 'def-index.tsv'
$versionFile = Join-Path $RimWorldDir 'Version.txt'
$gameVersion = (Get-Content $versionFile -TotalCount 1).Trim()
$needBuild = $Rebuild -or -not (Test-Path $indexFile)
if (-not $needBuild) {
    $first = Get-Content $indexFile -TotalCount 1
    if ($first -ne "#version`t$gameVersion") { $needBuild = $true }
}
if ($needBuild) {
    Write-Host "Building vanilla def index (one-time, ~15s)..." -ForegroundColor DarkGray
    if (-not (Test-Path $ReferenceDir)) { New-Item -ItemType Directory $ReferenceDir | Out-Null }
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add("#version`t$gameVersion")
    foreach ($r in Get-VanillaDefRoots) {
        foreach ($e in Get-Entries $r.Label $r.Path) { $lines.Add(("{0}`t{1}`t{2}`t{3}" -f $e.Label, $e.Name, $e.File, $e.Line)) }
    }
    [System.IO.File]::WriteAllLines($indexFile, $lines)
}
$entries = New-Object System.Collections.Generic.List[object]
foreach ($l in [System.IO.File]::ReadAllLines($indexFile)) {
    if ($l.StartsWith('#')) { continue }
    $p = $l.Split("`t")
    $entries.Add([pscustomobject]@{ Label = $p[0]; Name = $p[1]; File = $p[2]; Line = [int]$p[3] })
}
if ($Ours -and (Test-Path $ModDir)) { foreach ($e in Get-Entries 'OURS' $ModDir) { $entries.Add($e) } }
if ($Mods) {
    Write-Host "Scanning installed mods (slow)..." -ForegroundColor DarkGray
    foreach ($m in Get-InstalledModRoots) { foreach ($e in Get-Entries "mod:$($m.Name)" $m.FullName) { $entries.Add($e) } }
}

function Find-Name([string]$N) {
    if ($N.Contains('*') -or $N.Contains('?')) { return @($entries | Where-Object { $_.Name -like $N }) }
    return @($entries | Where-Object { $_.Name -eq $N })
}

$hits = Find-Name $Name
if ($hits.Count -eq 0) { Write-Host "No def or Name matching '$Name' found." -ForegroundColor Yellow; exit 1 }

$isWildcard = $Name.Contains('*') -or $Name.Contains('?')
if ($isWildcard -or (-not $Full -and -not $Chain)) {
    foreach ($h in $hits) { Write-Host ("{0,-14} {1,-40} {2}:{3}" -f $h.Label, $h.Name, $h.File, $h.Line) }
    if ($isWildcard) { Write-Host ("{0} match(es)" -f $hits.Count) -ForegroundColor DarkGray }
    exit 0
}

$docCache = @{}
$printed = @{}
function Show-Def([string]$DefName, [int]$Depth) {
    foreach ($h in (Find-Name $DefName)) {
        if (-not $docCache.ContainsKey($h.File)) {
            try { $docCache[$h.File] = Read-XmlFile $h.File } catch { $docCache[$h.File] = $null }
        }
        $doc = $docCache[$h.File]
        if (-not $doc) { continue }
        $typeFilter = '*'
        if ($Type) { $typeFilter = $Type }
        $nodes = $doc.SelectNodes(("/*/{0}[defName='{1}' or @Name='{1}']" -f $typeFilter, $DefName))
        foreach ($n in $nodes) {
            $key = "$($h.File)|$DefName|$($n.Name)"
            if ($printed.ContainsKey($key)) { continue }
            $printed[$key] = $true
            Write-Host ""
            Write-Host ("===== {0}{1}  <{2}>  [{3}] {4}" -f ('  ' * $Depth), $DefName, $n.Name, $h.Label, $h.File) -ForegroundColor Green
            Write-Host (Format-XmlNode $n)
            if ($Chain) {
                $parent = $n.GetAttribute('ParentName')
                if ($parent) { Show-Def $parent ($Depth + 1) }
            }
        }
    }
}
Show-Def $Name 0
