# Shared paths and project config for tools/*.ps1. Dot-source it: . "$PSScriptRoot\_common.ps1"
# Keep this file ASCII-only (Windows PowerShell 5.1 reads BOM-less scripts as ANSI).

$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot

$RimWorldDir = $env:RIMWORLD_DIR
if (-not $RimWorldDir) { $RimWorldDir = 'D:\SteamLibrary\steamapps\common\RimWorld' }
$SteamAppsDir   = Split-Path (Split-Path $RimWorldDir -Parent) -Parent
$WorkshopDir    = Join-Path $SteamAppsDir 'workshop\content\294100'
$LocalModsDir   = Join-Path $RimWorldDir 'Mods'
$GameDataDir    = Join-Path $RimWorldDir 'Data'
# 1.7+ (Waylith, .NET 10): game assemblies live in the install root. 1.6 and earlier used RimWorldWin64_Data\Managed.
$ManagedDir     = $RimWorldDir
if (-not (Test-Path (Join-Path $ManagedDir 'Assembly-CSharp.dll'))) { $ManagedDir = Join-Path $RimWorldDir 'RimWorldWin64_Data\Managed' }
$UserDataDir    = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios'
$ModDir         = Join-Path $RepoRoot 'mod'
$ReferenceDir   = Join-Path $RepoRoot '.reference'

# Project identity (written by the rimworld-new-mod skill). Defaults apply until the mod is scaffolded.
$Project = @{ ModName = ''; PackageId = ''; Prefix = ''; Namespace = ''; DevLinkName = 'rim_pmc_dev' }
$projectFile = Join-Path $PSScriptRoot 'project.psd1'
if (Test-Path $projectFile) {
    $loaded = Import-PowerShellDataFile $projectFile
    foreach ($k in $loaded.Keys) { $Project[$k] = $loaded[$k] }
}

function Write-Finding([string]$Level, [string]$Where, [string]$Message) {
    $color = switch ($Level) { 'ERROR' { 'Red' } 'WARN' { 'Yellow' } 'HIT' { 'Red' } 'INFO' { 'Cyan' } default { 'Gray' } }
    $loc = ''
    if ($Where) { $loc = " $Where" }
    Write-Host ("[{0}]{1}: {2}" -f $Level, $loc, $Message) -ForegroundColor $color
}

function Get-RelPath([string]$Path, [string]$Base = $RepoRoot) {
    $full = [System.IO.Path]::GetFullPath($Path)
    $b = [System.IO.Path]::GetFullPath($Base).TrimEnd('\') + '\'
    if ($full.StartsWith($b, [System.StringComparison]::OrdinalIgnoreCase)) { return $full.Substring($b.Length) }
    return $full
}

function Read-XmlFile([string]$Path) {
    # Returns [xml] or throws with a readable message
    $doc = New-Object System.Xml.XmlDocument
    $doc.PreserveWhitespace = $false
    $doc.Load($Path)
    return $doc
}

function Format-XmlNode([System.Xml.XmlNode]$Node) {
    $sw = New-Object System.IO.StringWriter
    $settings = New-Object System.Xml.XmlWriterSettings
    $settings.Indent = $true
    $settings.IndentChars = '  '
    $settings.OmitXmlDeclaration = $true
    $settings.ConformanceLevel = [System.Xml.ConformanceLevel]::Fragment
    $w = [System.Xml.XmlWriter]::Create($sw, $settings)
    $Node.WriteTo($w)
    $w.Flush()
    return $sw.ToString()
}

# All vanilla Defs folders (Core + DLCs), as "Label|Path"
function Get-VanillaDefRoots {
    Get-ChildItem $GameDataDir -Directory | ForEach-Object {
        $d = Join-Path $_.FullName 'Defs'
        if (Test-Path $d) { [pscustomobject]@{ Label = $_.Name; Path = $d } }
    }
}

# Every installed mod root (local Mods + workshop), excluding our own dev junction
function Get-InstalledModRoots {
    $roots = @()
    foreach ($base in @($LocalModsDir, $WorkshopDir)) {
        if (Test-Path $base) {
            $roots += Get-ChildItem $base -Directory | Where-Object {
                $_.Name -ne $Project.DevLinkName -and -not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint)
            }
        }
    }
    return $roots
}

function Get-ModDisplayName([string]$ModRoot) {
    $about = Join-Path $ModRoot 'About\About.xml'
    if (Test-Path $about) {
        try { $n = (Read-XmlFile $about).ModMetaData.name; if ($n) { return "$n [$((Split-Path $ModRoot -Leaf))]" } } catch {}
    }
    return (Split-Path $ModRoot -Leaf)
}
