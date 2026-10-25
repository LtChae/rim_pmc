using System.Collections.Generic;
using System.Linq;
using Verse;

namespace PMC
{
    /// <summary>
    /// Gives every weapon, apparel and supplied def (the entitlement lines, and lines plans can add) the "issued" marker comp, so vanilla and modded items
    /// can be company property without per-def XML patches. Runs after defs load, before any game starts.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class IssuedCompInjector
    {
        static IssuedCompInjector()
        {
            var supplied = new HashSet<ThingDef>();
            foreach (SupplyEntry line in Entitlement.Lines)
                supplied.Add(line.thing);
            // Lines a plan can add (and their CE ammo) must be markable too, or they never count as on hand.
            foreach (PlanDef plan in DefDatabase<PlanDef>.AllDefsListForReading)
            {
                foreach (PlanTierEffects tier in plan.tiers ?? new List<PlanTierEffects>())
                {
                    if (tier.supplyExtras.NullOrEmpty())
                        continue;
                    foreach (SupplyEntry line in Entitlement.WithAmmo(tier.supplyExtras))
                        supplied.Add(line.thing);
                }
            }

            int count = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (!CanBeIssued(def, supplied) || def.HasComp(typeof(CompIssued)))
                    continue;
                def.comps.Add(new CompProperties_Issued());
                count++;
            }
            PMCMod.Debug($"issued marker added to {count} defs");
            Log.Message("[PMC] supply entitlement: " + string.Join(", ", Entitlement.Lines.Select(l => $"{l.thing.defName} x{l.perMember}")) +
                        (Entitlement.CombatExtendedActive ? " (Combat Extended active)" : ""));
        }

        private static bool CanBeIssued(ThingDef def, HashSet<ThingDef> supplied)
        {
            if (def.category != ThingCategory.Item || def.IsCorpse || def.IsBlueprint || def.IsFrame)
                return false;
            if (!typeof(ThingWithComps).IsAssignableFrom(def.thingClass))
                return false;
            return def.IsApparel || def.IsWeapon || supplied.Contains(def);
        }
    }
}
