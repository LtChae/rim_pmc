---
name: rimworld-defs
description: Add or change RimWorld content through XML Defs (weapons, projectiles, apparel, pawnkinds, factions, research, buildings, recipes, hediffs, traits, thoughts, backstories, sounds) in this repo's mod/ folder. Covers inheritance, naming, balancing against vanilla, textures, and validation. Use for any new content that is data rather than behaviour.
---

# Author XML Defs

Read first: `docs/kb/02-xml-defs.md`. Then the matching section of `docs/kb/07-content-recipes.md`, and `08-assets-and-language.md` for textures and sounds.

## Procedure

1. **Find the vanilla analog** with the rimworld-lookup skill: `tools\find-def.ps1 <closest vanilla def> -Chain`. Note its abstract parent and the effective inherited values.
2. **Check the fields** you plan to use in the C# class (`.reference/decompiled/...`). Never guess a field name.
3. **Write the def** in `mod/Common/Defs/<Category>/<Prefix><Topic>.xml` (mirror vanilla folder names: `ThingDefs_Misc/Weapons`, `PawnKindDefs`, `FactionDefs`, `ResearchProjectDefs`, ...).
   - Inherit from the vanilla abstract parent (`ParentName="BaseHumanMakeableGun"`) or our own abstract base for families of similar items. Override only what differs.
   - Every `defName`, abstract `Name`, texture folder and key starts with the project prefix from `tools/project.psd1`.
   - `label` lowercase. `description`: written fresh, in-universe tone, 1-3 sentences, no copied text.
   - DLC-only references get `MayRequire="Ludeon.RimWorld.<DLC>"`.
4. **Balance** against vanilla: compare DPS, armor, mass, market value, work-to-make and research cost with 2-3 vanilla items of the same tier. State the reasoning briefly in an XML comment when values are unusual.
5. **Textures**: put them under `mod/Common/Textures/<Prefix-no-underscore>/...` with the naming the graphic class needs (`_north/_east/_south`, body types for worn apparel, `_m` masks). If art doesn't exist yet, temporarily reference a vanilla texPath and tell the user which textures are still needed (size and naming).
6. **Combat content** with CE active → also write the CE patch (rimworld-patch skill, `docs/kb/09-compat-combat-extended.md`).
7. **Validate**: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\validate.ps1`. Fix every ERROR; justify or fix WARNs.
8. **Test in game** with the rimworld-test skill: zero errors mentioning our defs, then check the info card ("i") values in game.

## Pitfalls

- Same defName as a vanilla or other-mod def silently **replaces** it. The validator warns for vanilla collisions.
- Inherited `<li>` lists append. Use `Inherit="False"` to replace (common with `weaponTags`, `apparel/tags`, `comps`).
- `costList` items need valid ThingDef defNames (`Steel`, `Plasteel`, `ComponentIndustrial`, `ComponentSpacer`, `Cloth`, `Uranium`, ...). Check with find-def.
- `weaponTags` and `apparel/tags` drive pawnkind gear generation. A new tag means only our pawnkinds use the item. Adding vanilla tags puts it into vanilla raids too, which is a design decision to confirm with the user.
- `researchViewX/Y` overlapping vanilla nodes makes the research tree unreadable. Use a custom `ResearchTabDef` for larger trees.
