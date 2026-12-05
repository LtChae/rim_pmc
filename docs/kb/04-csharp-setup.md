# 04 — C# Project Setup & Build

You only need C# when XML can't express the feature: new behaviour, new comp logic, UI, Harmony patches. Many mods are XML-only, so start there and add C# when needed.

## Verified working setup (tested 2026-10-16 with .NET SDK 10.0.401, 0 warnings)

Templates live in `.claude/skills/rimworld-new-mod/templates/`:

> **1.7 (2026-12-04): RimWorld moved off Unity to the Waylith engine on .NET 10 (CoreCLR).** The setup below is the 1.7 one. 1.6 used `net472` and Unity DLLs in `RimWorldWin64_Data\Managed`. That folder no longer exists, so a 1.6 DLL can't be rebuilt on this machine.

- `Directory.Build.props` (repo root) defines `RimWorldDir`, `RimWorldManaged` (= the install root in 1.7), `HarmonyDll` (Harmony mod's `1.7\Assemblies\0Harmony.dll`, Harmony 3), `ModAssembliesDir` (= `mod\1.7\Assemblies\`).
- `Project.csproj` → `src/<Name>/<Name>.csproj`:
  - `TargetFramework net10.0`, `LangVersion latest`. No reference-assembly NuGet package is needed.
  - References with `<Private>false</Private>`: `Assembly-CSharp`, `UnityStubs` (all `UnityEngine.*` types: `Rect`, `GUI`, `Mathf`, `Color`, `Graphics`, ...), `Waylith` (engine types that appear in game signatures, e.g. `DrawPropertyBlock` in `Graphics.DrawMesh`), `0Harmony`
  - Output goes straight to `mod/1.7/Assemblies/` without the TFM subfolder
- `ModEntry.cs`: `Mod` subclass + `ModSettings` + `Harmony.PatchAll(typeof(XMod).Assembly)`. Harmony 3 marks the parameterless `PatchAll()` obsolete.

1.7 runtime facts (from `RimWorld.runtimeconfig.json`):
- The runtime redirects `UnityEngine*`/`Unity.*` → `UnityStubs` and Prepatcher assemblies → `RimWorldWaylith.PrepatcherCompat`, so old net472 DLLs often still load. Don't rely on that for our own code.
- `WaylithClr.JitPatchableAssemblies` lists only `Assembly-CSharp`. Keep Harmony patches on `Assembly-CSharp` methods. Patches on `RimWorld.dll`, `Waylith*.dll` or BCL methods are untested and may not apply (e.g. if inlined).
- `harmony.log.txt` now sits beside `Player.log`.
- Executable is `RimWorld.exe` in the install root.

## Build

```powershell
dotnet build src\<Name>\<Name>.csproj -c Release     # release: no pdb
dotnet build src\<Name>\<Name>.csproj -c Debug       # pdb, for line numbers in stack traces
```

**The game must be closed** when you rebuild if it has loaded the DLL; Windows locks the file. RimWorld cannot hot-reload assemblies, so restart the game after each rebuild.

## Rules

- **Never ship** `0Harmony.dll`, `Assembly-CSharp.dll`, or any Unity DLL in `Assemblies/`. Harmony comes from the Harmony mod, declared in `modDependencies`.
- One assembly is usually enough. Name it after your namespace (e.g. `PMC.dll`).
- Don't reference other mods' DLLs unless you make a hard dependency. For soft compat, use reflection (`AccessTools.TypeByName("CombatExtended.Verb_ShootCE")`) or a separate compat assembly in a conditional load folder.
- Don't put `[assembly: ...]` version attributes in by hand; the SDK generates them.

## Using the decompiled game code

`.reference/decompiled/Assembly-CSharp/` is a full ILSpy project of the game (9,217 files). Regenerate it after a game update with `tools/decompile.ps1`. Grep it:

```powershell
# find a class
Get-ChildItem .reference -Recurse -Filter CompRefuelable.cs
# find who calls something (or use Claude's Grep tool on .reference/)
Get-ChildItem .reference\decompiled -Recurse -Filter *.cs | Select-String "Notify_UsedWeapon" | Select-Object -First 20
```

For a one-off type: `ilspycmd -t Verse.Pawn_EquipmentTracker "D:\SteamLibrary\steamapps\common\RimWorld\Assembly-CSharp.dll"`.

Decompiled code is for **reading only**. Don't paste large chunks of it into the mod; write your own implementation (see 11).
