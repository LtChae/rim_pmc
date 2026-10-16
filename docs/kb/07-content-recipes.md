# 07 — Content Recipes

How to add common content types. Each section says **which vanilla def to study** (`tools/find-def.ps1 <name> -Full`) and which fields matter. Write your own values and text. Don't copy a vanilla or mod def wholesale and rename it.

General workflow:
1. Find the closest vanilla analog and its abstract parent.
2. Inherit from the parent (`ParentName`), and set only what differs.
3. Balance against vanilla numbers (DPS, armor, market value, work to make), not against other mods.
4. Validate (`tools/validate.ps1`), deploy, load, and check the log.

---

## Ranged weapon (+ projectile)

Study: `BaseHumanMakeableGun`, `BaseBullet`, `Gun_AssaultRifle`, `Gun_Autopistol` (`Data/Core/Defs/ThingDefs_Misc/Weapons/RangedIndustrial.xml`).

```xml
<ThingDef ParentName="BaseHumanMakeableGun">
  <defName>PMC_Gun_Carbine</defName>
  <label>compact carbine</label>
  <description>...</description>
  <graphicData>
    <texPath>PMC/Weapons/Carbine</texPath>       <!-- Textures/PMC/Weapons/Carbine.png -->
    <graphicClass>Graphic_Single</graphicClass>
  </graphicData>
  <soundInteract>Interact_Rifle</soundInteract>
  <statBases>
    <WorkToMake>30000</WorkToMake>
    <Mass>2.8</Mass>
    <AccuracyTouch>0.6</AccuracyTouch> <AccuracyShort>0.7</AccuracyShort>
    <AccuracyMedium>0.6</AccuracyMedium> <AccuracyLong>0.45</AccuracyLong>
    <RangedWeapon_Cooldown>1.5</RangedWeapon_Cooldown>
  </statBases>
  <costList><Steel>50</Steel><ComponentIndustrial>5</ComponentIndustrial></costList>
  <recipeMaker>
    <researchPrerequisite>PrecisionRifling</researchPrerequisite>
    <skillRequirements><Crafting>6</Crafting></skillRequirements>
  </recipeMaker>
  <weaponTags><li>IndustrialGunAdvanced</li><li>PMC_Carbine</li></weaponTags>
  <verbs>
    <li>
      <verbClass>Verb_Shoot</verbClass>
      <hasStandardCommand>true</hasStandardCommand>
      <defaultProjectile>PMC_Bullet_Carbine</defaultProjectile>
      <warmupTime>1.0</warmupTime>
      <range>27.9</range>
      <burstShotCount>3</burstShotCount>
      <ticksBetweenBurstShots>8</ticksBetweenBurstShots>
      <soundCast>Shot_AssaultRifle</soundCast>
      <soundCastTail>GunTail_Medium</soundCastTail>
      <muzzleFlashScale>9</muzzleFlashScale>
    </li>
  </verbs>
  <tools> <!-- melee bash; copy the shape, not necessary to change -->
    <li><label>stock</label><capacities><li>Blunt</li></capacities><power>9</power><cooldownTime>2</cooldownTime></li>
  </tools>
</ThingDef>

<ThingDef ParentName="BaseBullet">
  <defName>PMC_Bullet_Carbine</defName>
  <label>carbine bullet</label>
  <graphicData><texPath>Things/Projectile/Bullet_Small</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
  <projectile>
    <damageDef>Bullet</damageDef>
    <damageAmountBase>9</damageAmountBase>
    <armorPenetrationBase>0.15</armorPenetrationBase>   <!-- optional; defaults derive from damage -->
    <stoppingPower>0.5</stoppingPower>
    <speed>70</speed>
  </projectile>
</ThingDef>
```

- `weaponTags` decide which **PawnKinds** spawn with the weapon (pawnkind `weaponTags`). Vanilla tags: `SimpleGun`, `IndustrialGunAdvanced`, `SniperRifle`, `GunHeavy`, `SpacerGun`, ...
- `range` max ~ 45 for normal guns. `warmupTime` + `RangedWeapon_Cooldown` + burst define DPS. Check the in-game info card ("i") to compare.
- Sounds: reuse vanilla SoundDefs (`Shot_*`, `GunTail_*`) unless you make your own (see 08).
- Combat Extended needs a separate patch (see 09).

## Apparel / armor

Study: `ApparelMakeableBase`, `ArmorMachineableBase`, `ArmorHelmetMakeableBase`, `Apparel_FlakVest`, `Apparel_AdvancedHelmet` (`Data/Core/Defs/ThingDefs_Misc/Apparel_*.xml`).

Key fields: `apparel/bodyPartGroups` (`Torso`, `Shoulders`, `Arms`, `Legs`, `FullHead`, `UpperHead`, `Eyes`), `apparel/layers` (`OnSkin`, `Middle`, `Shell`, `Belt`, `Overhead`, `EyeCover`), `apparel/wornGraphicPath` (needs directional textures per body type, see 08), `apparel/tags` (matched by pawnkind `apparelTags`), `statBases` `ArmorRating_Sharp/Blunt/Heat`, `Insulation_Cold/Heat`, `equippedStatOffsets`, `stuffCategories` + `costStuffCount` for stuff-made apparel.

## PawnKind (enemy/ally soldier types)

Study: `MercenaryBase`, `Mercenary_Gunner`, `Mercenary_Elite` (`PawnKindDefs_Humanlikes/PawnKinds_Mercenary.xml`).

Key fields: `race` (Human), `defaultFactionDef`, `combatPower` (raid points cost), `weaponTags` + `weaponMoney`, `apparelTags` + `apparelMoney` + `apparelRequired`, `itemQuality`, `techHediffsTags`/`techHediffsChance`, `inventoryOptions`, `backstoryFilters`, `isFighter`, `canBeSapper`.

## Faction

Study: `FactionBase`, `Pirate`, `OutlanderCivil` (`FactionDefs/Factions_Base.xml`).

Key fields: `pawnSingular`/`pawnsPlural`, `categoryTag`, `techLevel`, `pawnGroupMakers` (Combat/Trader/Settlement/Peaceful with weighted `options` of PawnKinds), `basicMemberKind`, `fixedName` or `factionNameMaker`, `settlementTexturePath`, `factionIconPath`, `colorSpectrum`, `backstoryFilters`, `maxConfigurableAtWorldCreation`, `configurationListOrderPriority`, `permanentEnemy`, `naturalEnemy`, `canMakeRandomly`, `raidCommonalityFromPointsCurve`, `xenotypeSet` (Biotech, use `MayRequire`), `requiredMemes`/`allowedMemes` (Ideology).

## Research project

Study: `ResearchProjectDefs/ResearchProjects_1.xml` (e.g. `Gunsmithing`, `PrecisionRifling`).

Fields: `baseCost`, `techLevel`, `prerequisites`, `researchViewX`/`researchViewY` (tree position; avoid overlapping vanilla, or make your own `tab` with a `ResearchTabDef`), `requiredResearchBuilding` (`HiTechResearchBench`), `requiredResearchFacilities`.

## Building / workbench

Study: `BuildingBase`, `TableMachining`, `Turret_MiniTurret`.

Fields: `thingClass` (`Building`, `Building_WorkTable`, `Building_TurretGun`), `graphicData` (`Graphic_Multi` for rotatable), `size`, `passability`, `fillPercent`, `castEdgeShadows`, `designationCategory` (`Production`, `Security`, `Furniture`, ...), `costList`/`stuffCategories`, `constructionSkillPrerequisite`, `researchPrerequisites`, `comps` (`CompProperties_Power` with `basePowerConsumption`, `CompProperties_Flickable`, `CompProperties_Breakdownable`, `CompProperties_Refuelable`), `building/` sub-node, `placeWorkers`, `inspectorTabs` (`ITab_Bills` for workbenches), `recipes`.

## Recipes

Items with `<recipeMaker>` auto-generate a `Make_<defName>` recipe on the listed `recipeUsers`. Write a `RecipeDef` (study `RecipeDefs/`) only for multi-product, ingredient-filter, or surgery recipes.

## Hediff (implants, buffs, injuries)

Study: `HediffDefs/` (e.g. `Hediffs_Global_Misc.xml`, `Hediffs_Local_Misc.xml`, and the `BodyParts/` subfolder for implants and prosthetics). Use `hediffClass` (`HediffWithComps`, `Hediff_Implant`, `Hediff_AddedPart`), `stages` (`capMods`, `statOffsets`, `statFactors`), and `comps` (`HediffCompProperties_Disappears`, `HediffCompProperties_SeverityPerDay`). Implants also need a `ThingDef` item and a surgery `RecipeDef` (`Recipe_InstallImplant`).

## Traits, thoughts, backstories

`TraitDefs/`, `ThoughtDefs/` and `BackstoryDefs/` have simple, self-explanatory structures. Backstories need `slot` (Childhood/Adulthood), `spawnCategories` (matches pawnkind or faction `backstoryFilters`), `skillGains`, `workDisables`, and `title`/`baseDesc` written by you.
