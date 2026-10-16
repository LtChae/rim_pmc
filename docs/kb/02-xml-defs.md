# 02 — XML Defs

A **Def** is a data template (ThingDef, PawnKindDef, ResearchProjectDef...). At load time XML is reflected onto C# classes: `<ThingDef>` becomes `Verse.ThingDef`, a child `<label>` sets the field `label`, and so on. To find which fields exist, read the class in `.reference/decompiled/Assembly-CSharp/` (e.g. `Verse/ThingDef.cs`, `Verse/PawnKindDef.cs`, `RimWorld/FactionDef.cs`).

## File skeleton

```xml
<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <ThingDef ParentName="BaseHumanMakeableGun">
    <defName>PMC_Gun_Example</defName>
    <label>example rifle</label>                 <!-- lowercase, game capitalizes where needed -->
    <description>Original text.</description>
    ...
  </ThingDef>
</Defs>
```

- Root element must be `<Defs>`. Multiple def types can share a file.
- `defName`: letters, digits, `_` and `-` only, no spaces, unique **per def type** across *all* mods. Always prefix it (e.g. `PMC_`).
- `label` is lowercase by convention and may not contain `[ ] { }` (a config error). `description` is plain text; `\n` gives a newline.

## Inheritance

```xml
<ThingDef Name="PMC_BaseRifle" ParentName="BaseHumanMakeableGun" Abstract="True">
  <techLevel>Industrial</techLevel>
  <statBases><Mass>3.5</Mass></statBases>
</ThingDef>

<ThingDef ParentName="PMC_BaseRifle">
  <defName>PMC_Gun_ServiceRifle</defName>
  <statBases><RangedWeapon_Cooldown>1.6</RangedWeapon_Cooldown></statBases>  <!-- merged with parent's statBases -->
  <weaponTags Inherit="False"><li>PMC_Rifle</li></weaponTags>             <!-- replaces parent's list -->
</ThingDef>
```

- `Name` is the inheritance handle (separate from `defName`). `Abstract="True"` means the node is only a template and is never instantiated.
- Children **merge** recursively: elements with the same tag overwrite scalar values, and `<li>` lists are **appended**. Use `Inherit="False"` on an element to replace instead of merge.
- `ParentName` can point to a vanilla or other mod's abstract `Name`, but only if that mod is loaded. Parents are global across mods.
- Inheritance is XML-level only. It happens before parsing, so it works for any def type.

## The `Class` attribute

Polymorphic fields take a `Class` that names the concrete C# type:

```xml
<comps>
  <li Class="CompProperties_Refuelable"> ... </li>   <!-- RimWorld namespace can be omitted -->
  <li><compClass>CompQuality</compClass></li>          <!-- comps with no properties class -->
</comps>
<modExtensions>
  <li Class="PMC.ContractExtension"> ... </li>          <!-- your own types need namespace -->
</modExtensions>
<thingClass>PMC.Building_ContractTerminal</thingClass>
```

Type lookup (`GenTypes.GetTypeInAnyAssembly`) searches the `Verse`, `RimWorld` and other common game namespaces without qualification. **Always fully qualify your own types.**

## Lists, dictionaries, references

```xml
<weaponTags><li>Gun</li><li>PMC_Rifle</li></weaponTags>      <!-- List<string> -->
<recipeUsers><li>TableMachining</li></recipeUsers>           <!-- List<ThingDef>: defNames resolved later -->
<costList><Steel>60</Steel><ComponentIndustrial>3</ComponentIndustrial></costList>  <!-- List<ThingDefCountClass> -->
<statBases><MarketValue>400</MarketValue></statBases>        <!-- List<StatModifier> -->
<skillRequirements><Crafting>6</Crafting></skillRequirements>
<countRange>2~5</countRange>                                 <!-- IntRange / FloatRange "min~max" -->
<color>(0.5, 0.4, 0.3)</color>                               <!-- Color; also (r,g,b,a) with 0-1 or 0-255 -->
<drawSize>(1.2, 1.2)</drawSize>                              <!-- Vector2 -->
```

Def references are stored as strings and resolved after all defs load. A wrong defName gives `Could not resolve cross-reference to Verse.ThingDef named X`.

## Optional content: MayRequire

```xml
<!-- whole def only loads if Biotech is active -->
<ThingDef ParentName="..." MayRequire="Ludeon.RimWorld.Biotech"> ... </ThingDef>

<!-- single list entry -->
<apparelTags>
  <li>IndustrialMilitaryBasic</li>
  <li MayRequire="Ludeon.RimWorld.Royalty">ImplantEmpireCommon</li>
</apparelTags>

<!-- any of several -->
<li MayRequireAnyOf="Ludeon.RimWorld.Ideology,Ludeon.RimWorld.Biotech">...</li>
```

`MayRequire` works on top-level defs (`LoadedModManager`), list items, and def-reference fields (`DirectXmlToObject`). It does **not** work on top-level patch `<Operation>`s. Use `PatchOperationFindMod` or LoadFolders conditions there (see 03).

## DefModExtension (attach custom data to any def)

```xml
<modExtensions>
  <li Class="PMC.ContractExtension">
    <hazardPay>1.5</hazardPay>
  </li>
</modExtensions>
```

C# side: `public class ContractExtension : DefModExtension { public float hazardPay = 1f; }`. Read it with `def.GetModExtension<ContractExtension>()`. This is the cleanest way to add data without subclassing defs.

## Common def types & where vanilla keeps examples

| Def | Vanilla folder (`Data/Core/Defs/`) |
|---|---|
| ThingDef: weapons | `ThingDefs_Misc/Weapons/` (`BaseWeapons.xml`, `RangedIndustrial.xml`, `RangedSpacer.xml`, `Melee*.xml`) |
| ThingDef: apparel | `ThingDefs_Misc/Apparel_*.xml` |
| ThingDef: buildings | `ThingDefs_Buildings/` (`Buildings_Base.xml` has `BuildingBase`) |
| ThingDef: items/resources | `ThingDefs_Items/` |
| ThingDef: races (Human, animals) | `ThingDefs_Races/` |
| PawnKindDef | `PawnKindDefs_Humanlikes/` (`PawnKinds_Mercenary.xml`, `PawnKinds_Pirate.xml`, ...) |
| FactionDef | `FactionDefs/` (`FactionBase` abstract) |
| ResearchProjectDef | `ResearchProjectDefs/` |
| RecipeDef | `RecipeDefs/` (most item recipes are auto-generated from `recipeMaker`) |
| HediffDef | `HediffDefs/` |
| TraitDef / ThoughtDef | `TraitDefs/`, `ThoughtDefs/` |
| IncidentDef | `Storyteller/` (`Incidents_*.xml`) |
| QuestScriptDef | `QuestScriptDefs/` (complex; study before attempting) |
| SoundDef | `SoundDefs/` |
| StatDef | `Stats/` |

DLC content lives in `Data/<DLC>/Defs` with the same layout. Use `tools/find-def.ps1 <defName or Name> [-Full]` to print any vanilla def.
