using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// One def of apparel, stocked in the employer's uniform color (as issued kit is dyed). The stock is bought, not
    /// issued, so it can be sold on like any other goods.
    /// </summary>
    public class StockGenerator_CompanyDyed : StockGenerator
    {
        public ThingDef thingDef;

        public override IEnumerable<string> ConfigErrors(TraderKindDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (thingDef == null)
                yield return "StockGenerator_CompanyDyed has no thingDef";
            else if (!thingDef.tradeability.TraderCanSell())
                yield return $"{thingDef} tradeability doesn't allow traders to sell it";
        }

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            foreach (Thing thing in StockGeneratorUtility.TryMakeForStock(thingDef, RandomCountOf(thingDef), faction))
            {
                SupplyDrops.DyeUniform(thing);
                yield return thing;
            }
        }

        public override bool HandlesThingDef(ThingDef def) => def == thingDef;
    }
}
