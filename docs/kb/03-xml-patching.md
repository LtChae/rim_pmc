# 03 — XML Patching (PatchOperations)

Patches edit the **unified XML document** after all mods' Defs are loaded but before they're parsed. Use patches to modify vanilla or other mods' defs; **never** redefine their defName.

Files go in `Patches/*.xml` inside a load folder. Root is `<Patch>`, with one `<Operation>` per change.

## Operation types (all in `Verse`, verified in decompile)

| Class | Purpose |
|---|---|
| `PatchOperationAdd` | Append `value` children into each matched node. `<order>Prepend</order>` to insert first |
| `PatchOperationInsert` | Insert `value` as sibling before (default) / after (`<order>Append</order>`) the match |
| `PatchOperationRemove` | Delete matched nodes |
| `PatchOperationReplace` | Replace matched nodes with `value` |
| `PatchOperationAttributeAdd` / `AttributeSet` / `AttributeRemove` | Attribute edits (`<attribute>`, `<value>`) |
| `PatchOperationAddModExtension` | Add `<li Class=...>` into `modExtensions`, creating the node if missing |
| `PatchOperationSetName` | Rename the matched element tag (`<name>`) |
| `PatchOperationConditional` | If `xpath` matches, run `<match>`, otherwise run `<nomatch>` |
| `PatchOperationTest` | Succeeds iff xpath matches (used inside Sequence) |
| `PatchOperationSequence` | `<operations><li Class=...>...</li></operations>`; stops at first failure |
| `PatchOperationFindMod` | `<mods><li>Mod Name</li></mods>`, then `<match>`/`<nomatch>`. Matches by mod **name** (About `<name>`), not packageId |

Each operation also accepts `<success>`: `Normal` (default; logs an error if it fails), `Always` (never errors), `Never`, `Invert`.

## Examples

```xml
<?xml version="1.0" encoding="utf-8"?>
<Patch>

  <!-- Add a comp to one vanilla def -->
  <Operation Class="PatchOperationAdd">
    <xpath>Defs/ThingDef[defName="Gun_AssaultRifle"]/comps</xpath>
    <value>
      <li Class="PMC.CompProperties_ServiceRecord" />
    </value>
  </Operation>

  <!-- Change a stat value; target the exact leaf -->
  <Operation Class="PatchOperationReplace">
    <xpath>Defs/ThingDef[defName="Gun_AssaultRifle"]/statBases/Mass</xpath>
    <value><Mass>3.2</Mass></value>
  </Operation>

  <!-- Safe add-or-replace: node may not exist -->
  <Operation Class="PatchOperationConditional">
    <xpath>Defs/ThingDef[defName="Apparel_FlakVest"]/comps</xpath>
    <nomatch Class="PatchOperationAdd">
      <xpath>Defs/ThingDef[defName="Apparel_FlakVest"]</xpath>
      <value><comps /></value>
    </nomatch>
  </Operation>

  <!-- DLC-dependent patch -->
  <Operation Class="PatchOperationFindMod">
    <mods><li>Biotech</li></mods>
    <match Class="PatchOperationAdd">
      <xpath>Defs/PawnKindDef[defName="PMC_Operator"]/apparelTags</xpath>
      <value><li>BiotechExampleTag</li></value>
    </match>
  </Operation>

  <!-- Several defs at once -->
  <Operation Class="PatchOperationAdd">
    <xpath>Defs/ThingDef[defName="Gun_AssaultRifle" or defName="Gun_ChainShotgun"]/weaponTags</xpath>
    <value><li>PMC_Issued</li></value>
  </Operation>

</Patch>
```

## XPath tips (XPath 1.0 only)

- Always start with `Defs/` and put the def type next: `Defs/ThingDef[...]`. Leading `//` scans the whole document, which is slow across ~400 mods.
- Match abstract parents by attribute: `Defs/ThingDef[@Name="BaseHumanMakeableGun"]`. Changes there flow to all children *that didn't override*, because inheritance resolves after patching.
- `Defs/ThingDef[defName="X"]/comps/li[@Class="CompProperties_Power"]`
- `Defs/ThingDef[contains(defName,"Gun_")]`, `[starts-with(defName,"PMC_")]`, `[not(comps)]`
- `PatchOperationAdd` fails (logs an error) if the xpath matches nothing. For optional targets, use `<success>Always</success>` or wrap in Conditional/FindMod.
- A patch that targets a *child's inherited* element fails, because the child's XML has no such node before inheritance. Either patch the parent, or Add the node to the child.

## Patching another mod

1. Find its defs in `...\Mods\<id>\...` or `workshop\content\294100\<id>\...` (read for names only; don't copy content).
2. Put the patch in a compat folder loaded with `IfModActive="their.packageid"` (LoadFolders) or wrap it in `PatchOperationFindMod` with their **display name**.
3. Add them to `loadAfter` if your *defs* need to override theirs. Patches don't need it.

## Performance

- Patches are a major cause of slow load times on large mod lists. Prefer one precise xpath over many broad ones.
- Use `PatchOperationSequence` only when the steps depend on each other. It aborts at the first failure, and then the error points at the sequence.
