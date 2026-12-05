<#
.SYNOPSIS
  (Re)generate the local decompiled reference of the game code into .reference\decompiled\ (gitignored).
  Run after a RimWorld update. Requires ilspycmd (dotnet tool install -g ilspycmd).

.EXAMPLE
  decompile.ps1                          # Assembly-CSharp only (~2 min)
  decompile.ps1 -Extra UnityStubs, Waylith      # 1.7: UnityEngine types live in UnityStubs
  decompile.ps1 -Type RimWorld.CompRefuelable    # print one type to stdout, no files written
#>
param([string[]]$Extra = @(), [string]$Type = '')
. "$PSScriptRoot\_common.ps1"

if (-not (Get-Command ilspycmd -ErrorAction SilentlyContinue)) { throw 'ilspycmd not found. Install: dotnet tool install -g ilspycmd' }
$asm = Join-Path $ManagedDir 'Assembly-CSharp.dll'

if ($Type) { & ilspycmd -t $Type $asm; exit $LASTEXITCODE }

$out = Join-Path $ReferenceDir 'decompiled'
$targets = @('Assembly-CSharp') + $Extra
foreach ($t in $targets) {
    $dll = Join-Path $ManagedDir "$t.dll"
    $dest = Join-Path $out $t
    if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
    New-Item -ItemType Directory $dest -Force | Out-Null
    Write-Host "Decompiling $t ..."
    & ilspycmd -p -o $dest $dll | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "ilspycmd failed for $t" }
    $n = (Get-ChildItem $dest -Recurse -Filter *.cs).Count
    Write-Host "  $n files -> $dest" -ForegroundColor Green
}
$version = (Get-Content (Join-Path $RimWorldDir 'Version.txt') -TotalCount 1).Trim()
Set-Content -Path (Join-Path $ReferenceDir 'VERSION.txt') -Value $version -Encoding ASCII
Write-Host "Reference matches game version $version"
