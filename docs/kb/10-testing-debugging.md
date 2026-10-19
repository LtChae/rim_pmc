# 10 — Testing & Debugging

## Dev loop

1. `tools/validate.ps1` catches structural XML mistakes before launching (fast).
2. `dotnet build` (if C# changed; **close the game first**).
3. `tools/deploy.ps1` (once): creates a junction `RimWorld\Mods\rim_pmc_dev` → `E:\Code\rim_pmc\mod`, so edits are live without copying. Add `-Activate` to append the packageId to `ModsConfig.xml` (a backup is made).
4. Launch the game. With `-quicktest` it skips the menu and generates a small dev colony:
   `& "D:\SteamLibrary\steamapps\common\RimWorld\RimWorldWin64.exe" -quicktest` (Steam must be running)
5. `tools/check-log.ps1` lists errors and warnings from `Player.log`; filter by our prefix with `-Filter PMC`.

**Testing with ~150 active mods is slow and noisy.** For fast iteration, the user can save a minimal mod list in the in-game Mods menu (Harmony, Core, DLCs, our mod, optionally CE) and switch lists. Changing the user's mod list is their decision, so ask first.

## Dev mode

Options → Dev mode. Then:
- **Debug log** window (bug icon / `~`): errors in red with stack traces.
- **Debug actions** (gear icon): *Spawn thing*, *Spawn pawn*, *Execute incident*, *Try place near thing*, *Kill*, *Damage*...
- **Hot reload defs**: Debug actions → General → "Hot reload Defs" (`PlayDataLoader.HotReloadDefs`). Re-reads XML defs without restarting, for quick tweaking of stats and labels. Not reliable for new defs, removed defs, patches, or textures. Restart to confirm.
- **Inspector**: dev-mode info on the selected thing (inspect pane extra lines).
- **Godmode**: instant build, no research requirement.
- **Tools → Def viewer / Translation report**.

## Reading Player.log

Location: `C:\Users\timga\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Player.log` (previous run: `Player-prev.log`). It is rewritten every launch.

Common errors and what they mean:

| Message (fragment) | Cause / fix |
|---|---|
| `XML error: <foo> doesn't correspond to any field in type ThingDef` | Wrong field name or wrong nesting. Check the C# class |
| `Could not resolve cross-reference to Verse.ThingDef named X` | Misspelled defName, or the def is in a DLC/mod that isn't loaded (use `MayRequire`) |
| `Could not find parent node named X` | `ParentName` typo or the parent's mod isn't loaded |
| `[ModName] Patch operation Verse.PatchOperationAdd(...) failed` | XPath matched nothing. Check the defName and path, or make the patch conditional |
| `Type X probably needs a StaticConstructorOnStartup attribute, because it has a field Y of type Z` | A static field holds a Unity object (Texture2D, Material, MaterialPropertyBlock, Graphic). Add `[StaticConstructorOnStartup]` to the class so it is built on the main thread. A warning, not an error, and it names only the type, so `check-log.ps1 -Mine -Warnings` matches it by our type names |
| `Could not load Texture2D at 'PMC/...'` / pink squares | Path wrong, file missing, or a missing `_south`/body-type variant |
| `Config error in X: ...` | `ConfigErrors()` validation; the message usually says exactly what's wrong |
| `Duplicate def X` / `Adding duplicate ThingDef name` | defName collision with vanilla or another mod. Rename with prefix |
| `Could not find type named PMC.X from node` | Wrong namespace in `Class=`/`thingClass`, or the assembly failed to load |
| `ReflectionTypeLoadException` / `Missing method` at startup | Built against a different game version, or referencing a missing DLL |
| `HarmonyException: Patching exception in method` | Patch target signature wrong or method renamed |
| `Exception ticking X` | Runtime exception in comp/thing tick. The stack trace shows the line (build Debug for line numbers) |

Errors from other mods are normal on big lists. Only care about errors that mention **our** defNames, namespace, packageId, or files. Compare against a log from a run *without* our mod if unsure.

## Save-compat testing

Before releasing an update: load a save made with the previous version, check the log, and let it run a few in-game days. Removing or renaming defs, classes, or Scribe labels breaks saves.
