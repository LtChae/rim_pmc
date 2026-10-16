# 04 — C# Project Setup & Build

You only need C# when XML can't express the feature: new behaviour, new comp logic, UI, Harmony patches. Many mods are XML-only, so start there and add C# when needed.

## Verified working setup (tested 2026-10-16 with .NET SDK 10.0.401, 0 warnings)

Templates live in `.claude/skills/rimworld-new-mod/templates/`:

- `Directory.Build.props` (repo root) defines `RimWorldDir`, `RimWorldManaged`, `HarmonyDll`, `ModAssembliesDir` (= `mod\1.6\Assemblies\`).
- `Project.csproj` → `src/<Name>/<Name>.csproj`:
  - `TargetFramework net472`, `LangVersion latest` (C# 12+ syntax compiles fine, since the language version is independent of the runtime; avoid APIs that are newer than .NET Framework 4.7.2)
  - `Microsoft.NETFramework.ReferenceAssemblies.net472` NuGet package, so no targeting-pack install is needed
  - References with `<Private>false</Private>`: `Assembly-CSharp`, `UnityEngine`, `UnityEngine.CoreModule`, `UnityEngine.IMGUIModule`, `UnityEngine.TextRenderingModule`, `0Harmony`
  - Output goes straight to `mod/1.6/Assemblies/` without the TFM subfolder
- `ModEntry.cs`: `Mod` subclass + `ModSettings` + `Harmony.PatchAll()`.

Add more Unity module references only when the compiler asks for them (e.g. `UnityEngine.AudioModule`, `UnityEngine.InputLegacyModule` for `Input`, `UnityEngine.ImageConversionModule`, `Unity.TextMeshPro`). The DLLs are all in `RimWorldWin64_Data\Managed`.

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

For a one-off type: `ilspycmd -t Verse.Pawn_EquipmentTracker "D:\SteamLibrary\steamapps\common\RimWorld\RimWorldWin64_Data\Managed\Assembly-CSharp.dll"`.

Decompiled code is for **reading only**. Don't paste large chunks of it into the mod; write your own implementation (see 11).
