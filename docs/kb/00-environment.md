# 00 — Environment & How the Game Loads Mods

## Paths (this machine)

- Game: `D:\SteamLibrary\steamapps\common\RimWorld` (`Version.txt` = `1.6.4871 rev590`)
- Executable: `RimWorld.exe` (1.7+; was `RimWorldWin64.exe`). Steam must be running.
- Vanilla data: `Data\Core`, `Data\Royalty`, `Data\Ideology`, `Data\Biotech`, `Data\Anomaly`, `Data\Odyssey`. Each has `Defs\` and `Languages\`. Vanilla **textures and sounds are not loose files**; they are packed into Unity assets. You can reference them by path (`Things/Item/Equipment/WeaponRanged/Autopistol`) but cannot browse them on disk.
- Game ships a small official `Source\` folder (~43 .cs files: ThingDef, JobDef, Building_Door, some comps and JobDrivers). The full decompile is in `.reference/`.
- Local mods: `...\RimWorld\Mods\<folder>`. Workshop mods: `D:\SteamLibrary\steamapps\workshop\content\294100\<workshopId>`.
- User data: `C:\Users\timga\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\`
  - `Player.log` (current session) and `Player-prev.log`
  - `Config\ModsConfig.xml`: `<activeMods>` list of packageIds in load order
  - `Config\Mod_<id>_<ModClass>.xml`: per-mod settings
  - `Saves\`

## Package IDs of official content

`ludeon.rimworld`, `ludeon.rimworld.royalty`, `ludeon.rimworld.ideology`, `ludeon.rimworld.biotech`, `ludeon.rimworld.anomaly`, `ludeon.rimworld.odyssey`. PackageIds are compared case-insensitively.

Common third-party IDs: Harmony `brrainz.harmony` (workshop 2009463077); Combat Extended `CETeam.CombatExtended`; VE Framework `OskarPotocki.VanillaFactionsExpanded.Core`; HAR `erdelf.HumanoidAlienRaces`.

## Load pipeline (simplified, from `Verse.PlayDataLoader` / `LoadedModManager`)

Phase names below are the `DeepProfiler` scopes in `LoadedModManager.LoadAllActiveMods`:

1. `InitializeMods`: read `ModsConfig.xml` and build the ordered list of active mods (`ModContentPack`). For each mod, resolve its **load folders** (LoadFolders.xml, else version folders, else root).
2. `LoadModContent`: load assemblies (`Assemblies\*.dll`) and queue textures, sounds and strings.
3. `CreateModClasses`: instantiate every `Verse.Mod` subclass. Harmony patches applied in a `Mod` constructor take effect here.
4. `LoadModXML` + `CombineIntoUnifiedXML`: all Def XML from every mod goes into **one** XML document.
5. `ApplyPatches`: run every mod's `Patches\*.xml`, in mod load order, against that unified document.
6. `ParseAndProcessXML`: resolve inheritance (`ParentName`), turn XML into Def objects, cross-reference (`defName` strings become object refs), and register in `DefDatabase<T>`.
7. Later, in `PlayDataLoader`: fill `[DefOf]` classes, `ResolveReferences`, `ConfigErrors()` (shown as red errors), then run `[StaticConstructorOnStartup]` static constructors on the main thread. That is the place to load textures.

Consequences:
- Patches run after **all** mods' defs are merged, so a patch can target any mod's defs regardless of load order. Load order only matters **between patches** (a later patch sees earlier patches' results).
- A def with the same `defName` and type as an existing one **replaces** it (the last loaded wins). Avoid this; patch instead.
- Code in a `Mod` constructor runs before defs exist. Don't touch `DefDatabase` there.

## Tools available

- `dotnet` SDK 10.0.401 (builds `net472` class libraries fine)
- `ilspycmd` 11.1 (global tool): `ilspycmd -t RimWorld.CompProperties_Refuelable "<Managed>\Assembly-CSharp.dll"` decompiles one type in ~5 s
- Unity is installed (`AppData\Local\Unity`). It is only needed for AssetBundles or custom shaders.
- No Python. Write scripts in PowerShell.
