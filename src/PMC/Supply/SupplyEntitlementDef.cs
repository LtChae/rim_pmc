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

    /// <summary>HQ's authorized stock per unit member, and how often it tops the unit up.</summary>
    public class SupplyEntitlementDef : Def
    {
        public float intervalDays = 5f;
        public List<SupplyEntry> entries = new List<SupplyEntry>();

        /// <summary>With Combat Extended: rounds of ammo authorized per issued CE weapon.</summary>
        public int ceRoundsPerWeapon = 150;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            foreach (SupplyEntry entry in entries)
            {
                if (entry.thing == null)
                    yield return "entry with no thing";
                else if (entry.thing.MadeFromStuff && entry.stuff == null)
                    yield return $"{entry.thing.defName} is made from stuff but the entry has no stuff";
            }
        }
    }
}
