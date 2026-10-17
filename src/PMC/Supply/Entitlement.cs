using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace PMC
{
    /// <summary>Resolves the active entitlement into concrete lines, adding CE ammo for issued guns when CE is loaded.</summary>
    public static class Entitlement
    {
        public const string CombatExtendedPackageId = "CETeam.CombatExtended";

        private static List<SupplyEntry> resolved;

        public static SupplyEntitlementDef Def => PMC_DefOf.PMC_StandardEntitlement;

        /// <summary>
        /// Suffix-tolerant: with both a local and a workshop copy installed, the active one is "..._steam",
        /// which ModsConfig.IsActive does not match.
        /// </summary>
        public static bool CombatExtendedActive => ModLister.AnyModActiveNoSuffix(new[] { CombatExtendedPackageId });

        /// <summary>Every line HQ supplies, per member.</summary>
        public static List<SupplyEntry> Lines
        {
            get
            {
                if (resolved == null)
                    resolved = Resolve();
                return resolved;
            }
        }

        private static List<SupplyEntry> Resolve()
        {
            var lines = new List<SupplyEntry>(Def.entries);
            if (!CombatExtendedActive)
                return lines;
            foreach (SupplyEntry entry in Def.entries)
            {
                ThingDef ammo = CEAmmoFor(entry.thing);
                if (ammo != null)
                    lines.Add(new SupplyEntry { thing = ammo, perMember = entry.perMember * Def.ceRoundsPerWeapon });
            }
            return lines;
        }

        /// <summary>
        /// The default ammo of a CE gun: CompProperties_AmmoUser.ammoSet.ammoTypes[0].ammo.
        /// Read by reflection so the mod never references CE's assembly.
        /// </summary>
        public static ThingDef CEAmmoFor(ThingDef weapon)
        {
            if (weapon?.comps == null)
                return null;
            try
            {
                foreach (CompProperties props in weapon.comps)
                {
                    Type type = props.GetType();
                    if (type.Name != "CompProperties_AmmoUser")
                        continue;
                    object ammoSet = AccessTools.Field(type, "ammoSet")?.GetValue(props);
                    if (ammoSet == null)
                        return null;
                    if (!(AccessTools.Field(ammoSet.GetType(), "ammoTypes")?.GetValue(ammoSet) is IList ammoTypes) || ammoTypes.Count == 0)
                        return null;
                    object link = ammoTypes[0];
                    FieldInfo ammoField = AccessTools.Field(link.GetType(), "ammo");
                    return ammoField?.GetValue(link) as ThingDef;
                }
            }
            catch (Exception e)
            {
                Log.Warning($"[PMC] could not read CE ammo for {weapon.defName}: {e.Message}");
            }
            return null;
        }
    }
}
