using System.Collections.Generic;
using Verse;

namespace PMC
{
    /// <summary>One line of HQ's authorized stock: how many of a thing each counted member is entitled to.</summary>
    public class SupplyEntry
    {
        public ThingDef thing;
        public ThingDef stuff;
        public float perMember = 1f;
    }

    /// <summary>A plan tier's multiplier on one entitlement line (PlanTierEffects.supplyFactors).</summary>
    public class SupplyFactor
    {
        public ThingDef thing;
        public float factor = 1f;
    }

    /// <summary>HQ's authorized stock per unit member, and how often it tops the unit up.</summary>
    public class SupplyEntitlementDef : Def
    {
        public float intervalDays = 5f;
        public List<SupplyEntry> entries = new List<SupplyEntry>();

        /// <summary>With Combat Extended: rounds of ammo authorized per issued CE weapon.</summary>
        public int ceRoundsPerWeapon = 150;

        /// <summary>Issued apparel is dyed the employer's color; this is the fallback when there is none.</summary>
        public UnityEngine.Color uniformColor = new UnityEngine.Color(0.36f, 0.40f, 0.26f);

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            foreach (SupplyEntry entry in entries)
            {
                // A missing stuff is fine: drops fall back to the def's default stuff (CE makes some vanilla
                // apparel stuffable, so a vanilla-correct entry may need one under CE).
                if (entry.thing == null)
                    yield return "entry with no thing";
            }
        }
    }
}
