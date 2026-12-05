---
name: rimworld-csharp
description: Implement RimWorld mod behaviour in C# in this repo's src/ project. Covers ThingComps/CompProperties, DefModExtensions, DefOf, Game/Map/World components, save data (Scribe), mod settings, gizmos, jobs, incidents and Harmony patches, plus building into mod/1.7/Assemblies. Use when XML alone can't express a feature, or when changing vanilla logic.
---

# Write C# for the mod

Read first: `docs/kb/05-csharp-api.md`, and `docs/kb/06-harmony.md` if you will patch vanilla. Project setup: `docs/kb/04-csharp-setup.md`. No `src/` yet → run the rimworld-new-mod skill step 3 first.

## Procedure

1. **Pick the least invasive extension point** (table in KB 05): DefModExtension < ThingComp < component < subclass < Harmony postfix < prefix < transpiler.
2. **Study the vanilla mechanism** in `.reference/decompiled/Assembly-CSharp/`: find a vanilla comp or class that does something similar, read how it's wired (props class, XML usage via `tools\find-def.ps1`, callers). Verify 1.6 signatures. Never write overrides from memory.
3. **Write the code** in `src/<Namespace>/`, one class per file, in folders by feature (`Comps/`, `Patches/`, `Defs/`, `UI/`). Namespace = project namespace. Use `"<Prefix>Key".Translate()` for user-facing text, with keys in `mod/Common/Languages/English/Keyed/`.
4. **Persist state** in `ExposeData`/`PostExposeData` with unique, stable Scribe labels. Null-check collections in `PostLoadInit`.
5. **Wire it up in XML**: `<li Class="<Namespace>.CompProperties_X">`, `<thingClass><Namespace>.X</thingClass>`, `<modExtensions>`... with fully qualified type names.
6. **Build** (close the game first if it loaded the DLL):
   ```powershell
   dotnet build src\<Namespace>\<Namespace>.csproj -c Debug
   ```
   It must succeed with 0 errors. Treat warnings seriously (CS0618 obsolete API, CS0108 hiding).
7. **Test** with the rimworld-test skill. Exceptions show the file and line with Debug builds.

## Harmony checklist

- Postfix first. Prefix-returning-false only with strong reason (it breaks other mods' prefixes).
- Target by `nameof()` when public, string + argument types when overloaded or non-public (e.g. protected `Tick`).
- Hot paths (ticks, rendering, stats, pathing): no LINQ or allocations, early return, cached lookups.
- One patch class per target method, named `Patch_<Type>_<Method>`.
- `Harmony.DEBUG` must never ship enabled.

## Originality

Decompiled vanilla code and other mods' sources are references. Write our implementation from understanding; don't transcribe. Run `tools\originality-check.ps1` after sessions where you read other mods' code.

## Performance & safety

- Use `CompTickInterval(int delta)` or `CompTickRare` instead of `CompTick` where possible, with the def's `tickerType` set to match.
- Use `Rand` (deterministic), not `System.Random`.
- Load textures only in `[StaticConstructorOnStartup]` classes.
- Guard against null `Map`, `Faction` and `pawn.apparel`/`equipment` (animals and mechs lack trackers).
- Wrap risky per-tick logic in try/catch with `Log.ErrorOnce`, to avoid spamming the log every tick.
