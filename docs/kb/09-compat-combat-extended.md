# 09 — Combat Extended Compatibility

The user plays with **Combat Extended** (`CETeam.CombatExtended`, local folder `Mods\2890901044`). CE replaces vanilla ballistics (ammo, bulk, armor penetration in mm and MPa, recoil). Weapons and armor that are not patched for CE either break or get auto-patched with poor values. Any combat content should ship a CE patch.

## Structure

Load the patches only when CE is active:

```xml
<!-- LoadFolders.xml -->
<li IfModActive="CETeam.CombatExtended">Compat/CombatExtended</li>
```

`Compat/CombatExtended/Patches/*.xml` hold the patches. Since the folder is conditional, you don't also need a `PatchOperationFindMod` wrapper.

## Guns: `CombatExtended.PatchOperationMakeGunCECompatible`

CE provides a custom patch operation that converts a vanilla-style gun in one go. Its fields, observed in CE's own `Patches/Core/ThingDefs_Misc/Weapons_Guns.xml`:

```xml
<Operation Class="CombatExtended.PatchOperationMakeGunCECompatible">
  <defName>PMC_Gun_Carbine</defName>
  <statBases>
    <Mass>..</Mass> <Bulk>..</Bulk>
    <SightsEfficiency>..</SightsEfficiency> <ShotSpread>..</ShotSpread> <SwayFactor>..</SwayFactor>
    <RangedWeapon_Cooldown>..</RangedWeapon_Cooldown>
  </statBases>
  <Properties>                     <!-- replaces the verb -->
    <verbClass>CombatExtended.Verb_ShootCE</verbClass>
    <hasStandardCommand>true</hasStandardCommand>
    <defaultProjectile>Bullet_556x45mmNATO_FMJ</defaultProjectile>   <!-- an existing CE bullet -->
    <warmupTime>..</warmupTime> <range>..</range>
    <burstShotCount>..</burstShotCount> <ticksBetweenBurstShots>..</ticksBetweenBurstShots>
    <recoilAmount>..</recoilAmount>
    <soundCast>..</soundCast> <soundCastTail>..</soundCastTail> <muzzleFlashScale>..</muzzleFlashScale>
  </Properties>
  <AmmoUser>
    <magazineSize>..</magazineSize> <reloadTime>..</reloadTime>
    <ammoSet>AmmoSet_556x45mmNATO</ammoSet>       <!-- reuse an existing CE ammo set when the calibre exists -->
  </AmmoUser>
  <FireModes>
    <aimedBurstShotCount>..</aimedBurstShotCount>
    <aiUseBurstMode>TRUE</aiUseBurstMode> <aiAimMode>AimedShot</aiAimMode>
  </FireModes>
  <weaponTags><li>CE_AI_AR</li></weaponTags>     <!-- CE AI role tags: CE_AI_AR, CE_AI_BROOM, CE_Sidearm, CE_OneHandedWeapon, ... -->
</Operation>
```

How to get values right:
1. Find the vanilla gun closest to yours in CE's patch (`...\Mods\2890901044\Patches\Core\ThingDefs_Misc\Weapons_Guns.xml`). Read how CE converts it, to *calibrate* your numbers.
2. Pick a real-world-like **calibre** that CE already has (`Defs/Ammo/` lists `AmmoSet_*`). Reusing CE's ammo integrates with CE's crafting and trading.
3. Write your own numbers from your gun's concept (barrel length, weight, calibre). Don't paste the stat block of another mod's similar gun.

## Melee tools

CE uses `CombatExtended.ToolCE` with `armorPenetrationSharp` / `armorPenetrationBlunt` and `linkedBodyPartsGroup`. Replace the `tools` node (`PatchOperationReplace` on `.../tools`).

## Apparel / armor

Add `Bulk`, `WornBulk`, and CE-scale `ArmorRating_Sharp` (mm RHA) and `ArmorRating_Blunt` (MPa) via `PatchOperationAdd`/`Replace` on `statBases`. Load-bearing gear can add `CarryBulk` and `CarryWeight` in `equippedStatOffsets`. Compare with CE's patches for vanilla flak vests and helmets (`Patches/Core/ThingDefs_Misc/Apparel_*.xml`) for scale.

## PawnKinds

CE generates ammo for pawns automatically from `CombatExtended.LoadoutPropertiesExtension` (an `modExtensions` entry with `primaryMagazineCount`). Study CE's `Patches/Core/PawnKindDefs_Humanlike/` for the shape.

## Testing

Enable CE plus our mod, start a dev quicktest, spawn the gun (Debug actions → Spawn thing), give it to a colonist, and fire at a target dummy. Check Player.log for `[CE]` warnings about unpatched weapons. CE's in-game "Ammo" tab should list the ammo.

## Gotcha: detecting CE in C# (`_steam` suffix)

When both a local copy (`RimWorld\Mods\...`) and a workshop copy of a mod are installed, the active one can get the package id `ceteam.combatextended_steam`. `ModsConfig.IsActive("CETeam.CombatExtended")` then returns **false**. Use `ModLister.AnyModActiveNoSuffix(new[] { "CETeam.CombatExtended" })` instead; vanilla `LoadFolders.xml` `IfModActive` already ignores the suffix. Verified on this machine 2026-10-16.
