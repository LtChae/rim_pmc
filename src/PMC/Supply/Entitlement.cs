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

        /// <summary>Every line of the standard entitlement, per member, before any plan changes it.</summary>
        public static List<SupplyEntry> Lines
        {
            get
            {
                if (resolved == null)
                    resolved = WithAmmo(Def.entries);
                return resolved;
            }
        }

        /// <summary>What HQ supplies right now: the entitlement as the active plans reshape it (PlanManager.ApplySupplyPlans).</summary>
        public static List<SupplyEntry> CurrentLines
        {
            get
            {
                List<SupplyEntry> planned = PlanManager.ApplySupplyPlans(Def.entries);
                return planned == null ? Lines : WithAmmo(planned);
            }
        }

        /// <summary>
        /// Copies the entries, merging repeats of the same thing and stuff, and adds CE ammo for every CE gun when CE is
        /// loaded: ceRoundsPerWeapon rounds per gun authorized.
        /// </summary>
        public static List<SupplyEntry> WithAmmo(IEnumerable<SupplyEntry> entries)
        {
            var lines = new List<SupplyEntry>();
            foreach (SupplyEntry entry in entries)
                Merge(lines, entry.thing, entry.stuff, entry.perMember);
            if (!CombatExtendedActive)
                return lines;
            foreach (SupplyEntry entry in entries)
            {
                ThingDef ammo = CEAmmoFor(entry.thing);
                if (ammo != null)
                    Merge(lines, ammo, null, entry.perMember * Def.ceRoundsPerWeapon);
            }
            return lines;
        }

        private static void Merge(List<SupplyEntry> lines, ThingDef thing, ThingDef stuff, float perMember)
        {
            SupplyEntry same = lines.Find(l => l.thing == thing && l.stuff == stuff);
            if (same != null)
                same.perMember += perMember;
            else
                lines.Add(new SupplyEntry { thing = thing, stuff = stuff, perMember = perMember });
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
