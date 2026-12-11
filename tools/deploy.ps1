<#
.SYNOPSIS
  Link the repo's mod/ folder into RimWorld's Mods folder via a directory junction (no admin needed),
  so the game always loads the live working copy.

.EXAMPLE
  deploy.ps1                 # create/verify junction  RimWorld\Mods\<DevLinkName> -> repo\mod
  deploy.ps1 -Activate       # also add our packageId to ModsConfig.xml (backup first; game must be closed)
  deploy.ps1 -Remove         # remove the junction only (never touches repo files)
#>
param([switch]$Activate, [switch]$Remove)
. "$PSScriptRoot\_common.ps1"

$link = Join-Path $LocalModsDir $Project.DevLinkName

if ($Remove) {
    if (Test-Path $link) {
        $item = Get-Item $link -Force
        if (-not ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "$link is a real folder, not a junction. Refusing to delete it." }
        [System.IO.Directory]::Delete($link)   # non-recursive: removes the link, not the target
        Write-Host "Removed junction $link"
    } else { Write-Host "No junction at $link" }
    exit 0
}

if (-not (Test-Path (Join-Path $ModDir 'About\About.xml'))) { throw "No mod at $ModDir (scaffold it first with the rimworld-new-mod skill)" }

if (Test-Path $link) {
    $item = Get-Item $link -Force
    if (-not ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "$link exists and is a real folder. Move it away first." }
    $target = $item.Target
    if ($target -is [array]) { $target = $target[0] }
    if ([System.IO.Path]::GetFullPath($target).TrimEnd('\') -ne [System.IO.Path]::GetFullPath($ModDir).TrimEnd('\')) {
        throw "$link points to '$target', not $ModDir. Remove it with -Remove first."
    }
    Write-Host "Junction OK: $link -> $ModDir" -ForegroundColor Green
} else {
    New-Item -ItemType Junction -Path $link -Target $ModDir | Out-Null
    Write-Host "Created junction: $link -> $ModDir" -ForegroundColor Green
}

if ($Activate) {
    if (Get-Process -Name RimWorld, RimWorldWin64 -ErrorAction SilentlyContinue) { throw 'RimWorld is running; close it before editing ModsConfig.xml (the game overwrites it on exit).' }
    $about = (Read-XmlFile (Join-Path $ModDir 'About\About.xml')).ModMetaData
    $pid_ = ([string]$about.packageId).ToLowerInvariant()
    $cfgPath = Join-Path $UserDataDir 'Config\ModsConfig.xml'
    $cfg = Read-XmlFile $cfgPath
    $active = $cfg.SelectSingleNode('/ModsConfigData/activeMods')
    $ids = @($active.SelectNodes('li') | ForEach-Object { $_.InnerText.ToLowerInvariant() })
    if ($ids -contains $pid_) { Write-Host "$pid_ already active." -ForegroundColor Green }
    else {
        $backup = "$cfgPath.bak-$(Get-Date -Format yyyyMMdd-HHmmss)"
        Copy-Item $cfgPath $backup
        $li = $cfg.CreateElement('li'); $li.InnerText = $pid_
        [void]$active.AppendChild($li)
        $cfg.Save($cfgPath)
        Write-Host "Activated $pid_ (appended to end of load order). Backup: $backup" -ForegroundColor Green
    }
    $deps = @($about.modDependencies.li | ForEach-Object { ([string]$_.packageId).ToLowerInvariant() } | Where-Object { $_ })
    foreach ($d in $deps) { if ($ids -notcontains $d) { Write-Finding 'WARN' 'ModsConfig' "dependency '$d' is not active" } }
}
