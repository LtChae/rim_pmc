---
name: rimworld-patch
description: Modify vanilla or other mods' RimWorld defs with XML PatchOperations (Add/Replace/Remove/Conditional/FindMod/Sequence/AddModExtension), and write compatibility patches for other mods, especially Combat Extended (PatchOperationMakeGunCECompatible, ammo sets, CE armor). Use when changing a def we don't own or adding cross-mod compatibility.
---

# Write XML patches

Read first: `docs/kb/03-xml-patching.md`. For CE: `docs/kb/09-compat-combat-extended.md`.

## Procedure

1. **Confirm the target**: `tools\find-def.ps1 <defName> -Full` (vanilla) or `-Mods` (other mods). Look at the *raw* XML of the target: a patch sees nodes before inheritance, so an inherited element doesn't exist on the child.
2. **Choose the operation** (the table in KB 03). Prefer the narrowest one: Replace a leaf rather than a whole subtree; Add into an existing list.
3. **Write the xpath** starting with `Defs/<DefType>[defName="..."]`. Never start with `//`. Combine several defs with `or` rather than duplicating operations.
4. **Make optional targets safe**:
   - Node may be missing → `PatchOperationConditional` (`nomatch` creates it).
   - Target belongs to a DLC/mod → put the file in a conditional load folder (`mod/Compat/<Mod>/Patches`, with `IfModActive="<packageId>"` in LoadFolders.xml), or wrap in `PatchOperationFindMod` (matches the mod's **display name**).
   - `MayRequire` does not work on top-level `<Operation>`s.
5. **Place it**: `mod/Common/Patches/<Prefix><Target>.xml` for vanilla, `mod/Compat/<ModName>/Patches/` for mods.
6. **Validate**: `tools\validate.ps1`, then load the game and run `tools\check-log.ps1 -Mine`. A failed patch logs `Patch operation ... failed` with our file path.

## Combat Extended patches for our weapons and armor

1. Make sure `mod/LoadFolders.xml` has `<li IfModActive="CETeam.CombatExtended">Compat/CombatExtended</li>`.
2. For each gun, write `CombatExtended.PatchOperationMakeGunCECompatible` (field shape in KB 09). Choose an existing CE calibre (`Grep "AmmoSet_" D:\SteamLibrary\steamapps\common\RimWorld\Mods\2890901044\Defs\Ammo`) and its matching CE projectile.
3. To calibrate values, read how CE converts the most similar **vanilla** gun (`...\Mods\2890901044\Patches\Core\ThingDefs_Misc\Weapons_Guns.xml`), then derive our own numbers from our gun's concept. Don't paste another mod's stat block.
4. Melee tools → `CombatExtended.ToolCE`. Apparel → `Bulk`, `WornBulk`, CE-scale armor ratings.
5. Test with CE enabled: spawn the item, check the info card for CE stats, fire it, and check the log for `[CE]` warnings.

## Pitfalls

- Replacing an entire `comps` or `verbs` node wipes other mods' additions. Add or replace individual `li`s instead.
- `PatchOperationSequence` stops at the first failed step. Only use it for dependent steps.
- Patching an abstract parent (`[@Name="..."]`) affects every child that doesn't override that node, including other mods' children. Be deliberate.
