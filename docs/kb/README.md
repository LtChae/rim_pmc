# RimWorld Modding Knowledge Base

Written for RimWorld **1.6** and checked against the local install (1.6.4871) and its decompiled code. Each file covers one topic, so read only what the task needs.

| # | File | Read when |
|---|---|---|
| 00 | [environment.md](00-environment.md) | You need a path, a log, or to know how the game loads mods |
| 01 | [mod-structure.md](01-mod-structure.md) | Creating or reorganizing the mod: About.xml, LoadFolders, versioned folders |
| 02 | [xml-defs.md](02-xml-defs.md) | Writing any Def: inheritance, `Class=`, lists, `MayRequire`, naming |
| 03 | [xml-patching.md](03-xml-patching.md) | Changing vanilla or other mods' defs with PatchOperations |
| 04 | [csharp-setup.md](04-csharp-setup.md) | Creating or building the C# assembly |
| 05 | [csharp-api.md](05-csharp-api.md) | Writing C#: comps, DefModExtension, DefOf, components, saving, settings |
| 06 | [harmony.md](06-harmony.md) | Changing vanilla *behaviour* (not data) |
| 07 | [content-recipes.md](07-content-recipes.md) | Adding weapons, apparel, pawnkinds, factions, research, buildings, hediffs |
| 08 | [assets-and-language.md](08-assets-and-language.md) | Textures, sounds, translation keys |
| 09 | [compat-combat-extended.md](09-compat-combat-extended.md) | Making combat content work with Combat Extended (the user runs CE) |
| 10 | [testing-debugging.md](10-testing-debugging.md) | Deploying, dev mode, reading errors, common error messages |
| 11 | [originality.md](11-originality.md) | **Always** before borrowing ideas from another mod, and before release |
| 12 | [publishing.md](12-publishing.md) | Preparing a Steam Workshop release |
| 13 | [custom-timetable-blocks.md](13-custom-timetable-blocks.md) | Adding a schedule-tab assignment (the patches it needs, save risk) |
| 14 | [art-style.md](14-art-style.md) | Painting textures: tools, RimWorld look, sizes, file and mask naming, placeholder list |

## Ground-truth sources, in order of trust

1. **Decompiled game code**: `.reference/decompiled/Assembly-CSharp/` (namespaces `Verse`, `RimWorld`, `Verse.AI`, `RimWorld.Planet`, …). This is what the game actually does.
2. **Vanilla XML**: `D:\SteamLibrary\steamapps\common\RimWorld\Data\*\Defs`. It is the best example of correct def usage. Use `tools/find-def.ps1`.
3. **ModUpdating.txt** in the game folder. It is official but old (it ends around 1.1/1.5 notes).
4. Installed mods. They show patterns but can be outdated or wrong, and must not be copied (see 11).
5. Web tutorials, which are often for 1.0–1.4. Verify against sources 1 and 2.

## Fast lookups

```powershell
# Show a vanilla def (any DLC) by defName or abstract Name
powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 Gun_AssaultRifle
powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 BaseHumanMakeableGun -Full

# Which XML fields does a def/props class accept? Read its public fields:
#   .reference/decompiled/Assembly-CSharp/Verse/ThingDef.cs
#   .reference/decompiled/Assembly-CSharp/RimWorld/CompProperties_Refuelable.cs
```

The C# class name is the XML tag name. A public field name is the XML child element name. List fields use `<li>` children. Dictionaries use either `<key>value</key>` pairs or `<li><key/><value/></li>`.
