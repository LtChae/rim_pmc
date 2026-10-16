# 01 — Mod Structure

Official reference: `ModUpdating.txt` sections *MOD FILE STRUCTURE*, *MOD METADATA*. Loader code: `Verse/ModMetaData.cs`, `Verse/ModLoadFolders.cs`, `Verse/ModContentPack.cs`.

## Recommended layout for this project

```
mod/                              <- junctioned into RimWorld\Mods\ by tools/deploy.ps1
  About/
    About.xml                     required
    Preview.png                   workshop/mod-list image, ~2.468:1 aspect (e.g. 640x260 or larger)
    ModIcon.png                   optional small square icon shown in mod list
  LoadFolders.xml                 controls which folders load per game version
  Common/                         content shared by every supported version
    Defs/  Patches/  Languages/  Textures/  Sounds/
  1.6/                            version-specific content
    Assemblies/                   compiled DLLs (output of src/)
    Defs/  Patches/
  Compat/
    CombatExtended/Patches/       loaded only if CE is active (via LoadFolders)
src/
  <AssemblyName>/<AssemblyName>.csproj
```

Folder names inside a load folder are fixed: `Defs`, `Patches`, `Languages`, `Textures`, `Sounds`, `Assemblies`, `AssetBundles`. Sub-folder names *inside* `Defs/` are free (mirror vanilla: `ThingDefs_Misc/`, `ResearchProjectDefs/`...).

## About.xml

```xml
<?xml version="1.0" encoding="utf-8"?>
<ModMetaData>
  <name>My Mod Name</name>
  <author>YourName</author>
  <packageId>YourName.ModName</packageId>
  <modVersion>0.1.0</modVersion>                 <!-- optional, shown in UI -->
  <supportedVersions>
    <li>1.6</li>
  </supportedVersions>
  <description>What it does, in your own words.</description>
  <url>https://github.com/you/repo</url>       <!-- optional -->
  <modDependencies>                             <!-- only if you ship an assembly that uses Harmony -->
    <li>
      <packageId>brrainz.harmony</packageId>
      <displayName>Harmony</displayName>
      <steamWorkshopUrl>steam://url/CommunityFilePage/2009463077</steamWorkshopUrl>
      <downloadUrl>https://github.com/pardeike/HarmonyRimWorld/releases/latest</downloadUrl>
    </li>
  </modDependencies>
  <loadAfter>
    <li>brrainz.harmony</li>
    <li>Ludeon.RimWorld</li>
  </loadAfter>
</ModMetaData>
```

packageId rules: alphanumeric and dots only, at least one dot, no `..`, cannot start or end with a dot, ≤ 60 chars, cannot contain "Ludeon". It must be unique; the game refuses two mods with the same id. **Choose it once and never change it**, because saves and other mods reference it.

Other fields: `incompatibleWith`, `loadBefore`, versioned variants `descriptionsByVersion`, `modDependenciesByVersion`, `loadAfterByVersion`, ... (`<v1.6>...</v1.6>` children). Unknown custom fields need `IgnoreIfNoMatchingField="True"`.

Don't list DLCs in `modDependencies`. To require a DLC for some content, use `MayRequire` (see 02) or LoadFolders conditions.

## LoadFolders.xml

```xml
<?xml version="1.0" encoding="utf-8"?>
<loadFolders>
  <v1.6>
    <li>/</li>                     <!-- mod root: About is always read; root Defs/Textures would load too -->
    <li>Common</li>
    <li>1.6</li>
    <li IfModActive="CETeam.CombatExtended">Compat/CombatExtended</li>
    <li IfModNotActive="CETeam.CombatExtended">Compat/NoCE</li>
    <li IfModActive="Ludeon.RimWorld.Biotech">Compat/Biotech</li>
  </v1.6>
</loadFolders>
```

- Attributes supported (from `ModLoadFolders.cs`): `IfModActive` (true if **any** id in a comma-separated list is active), `IfModActiveAll` (all must be active), `IfModNotActive` (none may be active).
- Order matters: later folders take priority for same-path textures, and their Defs and Patches load later.
- If the running version has no `<vX.Y>` entry, the game uses the highest defined version ≤ current, then a `<default>` entry.
- **Without** a LoadFolders.xml (`ModContentPack.InitLoadFolders`), the game loads: the exact version folder (`1.6/`, or the closest lower version folder), then `Common/` (picked up automatically), then the root. That is fine for single-version mods. Use LoadFolders.xml once you need conditional compat folders.

## Multi-version support

Only support **1.6** unless the user asks otherwise. Old versions need separate assemblies (APIs differ) and separate defs where vanilla changed.

## Naming conventions (to avoid collisions with ~400 other mods)

- Pick a short unique **prefix** (e.g. `PMC_`) and use it for every `defName`, abstract `Name`, texture folder (`Textures/PMC/...`), translation key and C# namespace.
- defName: `PMC_Gun_ServiceRifle`, `PMC_Apparel_PlateCarrier`, `PMC_Research_Contracts`.
- Abstract parents: `PMC_BaseRifle`.
- Translation keys: `PMC_Settings_Title`.
- Harmony id: the packageId.
