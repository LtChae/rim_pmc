<#
.SYNOPSIS
  Summarize errors/warnings from RimWorld's Player.log. Player.log has no severity tags, so entries are
  grouped (message + stack trace / "Start of stack trace" blocks) and classified by keywords.

.EXAMPLE
  check-log.ps1                  # all error-like entries, noise filtered
  check-log.ps1 -Mine            # only entries mentioning our prefix / packageId / namespace / dev folder
  check-log.ps1 -Filter PMC_     # only entries containing a string
  check-log.ps1 -Prev            # read Player-prev.log (previous session)
  check-log.ps1 -Warnings        # include warning-like entries
  check-log.ps1 -Stack 20        # show up to 20 stack lines per entry (default 6)
#>
param([string]$Filter = '', [switch]$Mine, [switch]$Prev, [switch]$Warnings, [int]$Stack = 6)
. "$PSScriptRoot\_common.ps1"

$logName = 'Player.log'; if ($Prev) { $logName = 'Player-prev.log' }
# 1.7+ writes Logs\Player.log; 1.6 and earlier wrote Player.log in the user data root
$log = Join-Path (Join-Path $UserDataDir 'Logs') $logName
if (-not (Test-Path $log)) { $log = Join-Path $UserDataDir $logName }
if (-not (Test-Path $log)) { throw "Log not found: $log" }
# 1.7+ lines look like "2026-12-04 20:28:38.344 ERROR [Verse] message"; severity comes from the tag
$tagRx = '^\d{4}-\d\d-\d\d [\d:.]+\s+(TRACE|DEBUG|INFO|WARN|WARNING|ERROR|FATAL)\s+(?:\[[^\]]*\]\s*)?'
# The game holds the file open; read with shared access
$fs = [System.IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
$sr = New-Object System.IO.StreamReader($fs)
$lines = $sr.ReadToEnd() -split "`r?`n"
$sr.Close()

$noise = @(
    '^Fallback handler could not load library',
    "^Texture '' has dimensions",
    '^\(Filename: ',
    '^UnloadTime:',
    '^Unloading \d+ unused Assets',
    '^\[ALLOC_',
    '^Memory Statistics:'
)
$errRx  = '(?i)(exception|error|failed|could not|couldn''t|cannot|can''t|not found|invalid|duplicate|missing|doesn''t correspond|null ?reference)'
# "probably needs a StaticConstructorOnStartup attribute" is RimWorld's startup check for static Unity fields (no "warning" in it)
$warnRx = '(?i)(warning|deprecated|obsolete|is not a multiple|unused|probably needs)'

# group into entries
$entries = New-Object System.Collections.Generic.List[object]
$cur = $null; $inBlock = $false
$tagged = @($lines | Select-Object -First 200 | Where-Object { $_ -match $tagRx }).Count -gt 0
for ($i = 0; $i -lt $lines.Count; $i++) {
    $l = $lines[$i]
    if ($tagged) {
        # Tagged format: a tag starts an entry; everything else (message continuation, stack) belongs to it
        if ($l -match $tagRx) {
            $cur = [pscustomobject]@{ Line = $i + 1; Head = $l; Body = New-Object System.Collections.Generic.List[string] }
            $entries.Add($cur)
        } elseif ($cur -and $l.Trim() -ne '') { $cur.Body.Add($l) }
        continue
    }
    if ($l -match '^\[.* - Start of stack trace\]$') {
        $cur = [pscustomobject]@{ Line = $i + 1; Head = $l; Body = New-Object System.Collections.Generic.List[string] }
        $entries.Add($cur); $inBlock = $true; continue
    }
    if ($inBlock) {
        if ($l -eq '[End of stack trace]') { $inBlock = $false; continue }
        $cur.Body.Add($l); continue
    }
    if ($l -match '^\s' -or $l -match '^(at |Source file: |file: |Verse\.Log:|UnityEngine\.|\(wrapper|Rethrow as )') {
        if ($cur) { $cur.Body.Add($l) }
        continue
    }
    if ($l.Trim() -eq '') { continue }
    $cur = [pscustomobject]@{ Line = $i + 1; Head = $l; Body = New-Object System.Collections.Generic.List[string] }
    $entries.Add($cur)
}

$needles = @()
if ($Filter) { $needles += $Filter }
if ($Mine) {
    foreach ($k in @('Prefix', 'PackageId', 'Namespace', 'DevLinkName', 'ModName')) { if ($Project[$k]) { $needles += $Project[$k] } }
    if ($needles.Count -eq 0) { throw 'No project identity in tools\project.psd1; use -Filter instead.' }
}
# Some game messages name only a type ("Type CompUnitColors probably needs ..."), so with -Mine also match the types
# declared in src/ as whole words. Short names (under 8 chars) are left out: too likely to be ordinary words.
$typeRx = $null
if ($Mine) {
    $srcDir = Join-Path $RepoRoot 'src'
    if (Test-Path $srcDir) {
        $types = Get-ChildItem $srcDir -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } |
            Select-String -Pattern '\b(?:class|struct|interface|enum)\s+(\w+)' -AllMatches |
            ForEach-Object { $_.Matches } | ForEach-Object { $_.Groups[1].Value } |
            Where-Object { $_.Length -ge 8 } | Sort-Object -Unique
        if ($types) { $typeRx = '\b(' + (($types | ForEach-Object { [regex]::Escape($_) }) -join '|') + ')\b' }
    }
}

$shown = 0; $errCount = 0; $warnCount = 0
$seen = @{}
foreach ($e in $entries) {
    $skip = $false
    foreach ($n in $noise) { if ($e.Head -match $n) { $skip = $true; break } }
    if ($skip) { continue }
    $text = $e.Head + "`n" + ($e.Body -join "`n")
    $level = $null
    if ($e.Head -match $tagRx) {
        # Tagged (1.7+): trust the tag. Every tagged line carries a stack trace, so keyword matching would flag INFO lines.
        switch -Regex ($Matches[1]) { '^(ERROR|FATAL)$' { $level = 'ERROR' } '^WARN' { $level = 'WARN' } }
    }
    elseif ($e.Head -match 'Start of stack trace' -or $text -match $errRx) { $level = 'ERROR' }
    elseif ($text -match $warnRx) { $level = 'WARN' }
    if (-not $level) { continue }
    if ($level -eq 'WARN' -and -not $Warnings) { continue }
    if ($needles.Count -gt 0) {
        $hit = $false
        foreach ($n in $needles) { if ($text.IndexOf($n, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $hit = $true; break } }
        if (-not $hit -and $typeRx -and $text -cmatch $typeRx) { $hit = $true }
        if (-not $hit) { continue }
    }
    $sig = $e.Head -replace '^\d{4}-\d\d-\d\d [\d:.]+\s+', ''
    if ($seen.ContainsKey($sig)) { $seen[$sig]++; continue }
    $seen[$sig] = 1
    if ($level -eq 'ERROR') { $errCount++ } else { $warnCount++ }
    $shown++
    $color = 'Red'; if ($level -eq 'WARN') { $color = 'Yellow' }
    Write-Host ("[{0}] line {1}: {2}" -f $level, $e.Line, $e.Head) -ForegroundColor $color
    $body = @($e.Body | Where-Object { $_.Trim() -ne '' })
    foreach ($b in ($body | Select-Object -First $Stack)) { Write-Host "    $b" -ForegroundColor DarkGray }
    if ($body.Count -gt $Stack) { Write-Host ("    ... {0} more line(s)" -f ($body.Count - $Stack)) -ForegroundColor DarkGray }
}
$repeats = ($seen.Values | Where-Object { $_ -gt 1 } | Measure-Object).Count
Write-Host ''
Write-Host ("{0}: {1} error entr(ies), {2} warning entr(ies) shown; {3} repeated message(s) collapsed. Log: {4}" -f $logName, $errCount, $warnCount, $repeats, $log)
