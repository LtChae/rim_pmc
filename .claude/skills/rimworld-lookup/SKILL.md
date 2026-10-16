---
name: rimworld-lookup
description: Look up RimWorld ground truth before writing defs, patches or C#. Covers vanilla def XML (Core + DLCs, with parent chains), which XML fields a def or comp class accepts, game C# behaviour in the local decompile, and how other installed mods solve a problem (learn only, never copy). Use whenever unsure of a defName, field name, class, method signature or vanilla value.
---

# Look it up (don't guess)

Order of trust: decompiled code > vanilla XML > ModUpdating.txt > installed mods > web tutorials (often outdated).

## Vanilla defs

```powershell
# where is it? (wildcards ok)
powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 Gun_AssaultRifle
powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 "Apparel_*"
# full XML + inherited parents (to see the effective values)
powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 Gun_AssaultRifle -Chain
# narrow by def type when a name exists for several types
powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 Pirate -Type FactionDef -Full
# include our own mod
powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 "PMC_*" -Ours
```

For broader questions ("which defs use CompProperties_Explosive?"), use Grep on `D:\SteamLibrary\steamapps\common\RimWorld\Data` with glob `*.xml`.

## Which XML fields exist?

XML tag = C# public field. Open the class in `.reference/decompiled/Assembly-CSharp/`:
- `Verse/ThingDef.cs`, `Verse/PawnKindDef.cs`, `RimWorld/FactionDef.cs`, `Verse/HediffDef.cs`, `Verse/ResearchProjectDef.cs`, `Verse/RecipeDef.cs`, `Verse/VerbProperties.cs`, `Verse/ProjectileProperties.cs`, `RimWorld/ApparelProperties.cs`, `RimWorld/BuildingProperties.cs`
- comps: `RimWorld/CompProperties_<Name>.cs` (+ `Comp<Name>.cs` for behaviour)

Use Glob, e.g. `.reference/decompiled/**/CompProperties_Explosive.cs`, then Read. Defaults on fields are the values used when XML omits them.

If `.reference/` is missing or `.reference/VERSION.txt` differs from the game's `Version.txt`, regenerate it: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\decompile.ps1` (~2 min). For a single type without regenerating: `tools\decompile.ps1 -Type Verse.Pawn_EquipmentTracker`.

## Game behaviour / API

Grep `.reference/decompiled/Assembly-CSharp` for the method or a log string you saw. Read callers to understand when hooks fire. Verify signatures here before writing Harmony patches. 1.6 changed several (e.g. protected `Tick()`, `TickInterval(int delta)`, `PlanetTile`).

## Learning from installed mods

Local: `D:\SteamLibrary\steamapps\common\RimWorld\Mods\<id>`. Workshop: `D:\SteamLibrary\steamapps\workshop\content\294100\<id>`. Map ids to names via each `About/About.xml`.

- `tools\find-def.ps1 <name> -Mods` searches defs across all mods (slow).
- Grep with glob `*.xml` for a technique (e.g. `PatchOperationMakeGunCECompatible`, `IfModActive`).
- A few mods ship C# source (`Source/` folders, e.g. Mods\3634353108, Mods\2033979700, Mods\Prepatcher, Mods\rimworld-defload-cache).

**Rules (docs/kb/11-originality.md):** extract the *pattern* (which def/comp/hook/xpath), summarize it in your own words, then write our own implementation from that summary. Never paste their text, numbers tables, code or assets. Never reuse their defNames, texture paths or keys.

## Recording knowledge

If a lookup reveals something non-obvious and reusable (a gotcha, a 1.6 change, a useful vanilla example), add it to the relevant `docs/kb/*.md` file so the next task doesn't need to rediscover it.
