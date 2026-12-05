using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// One def of Combat Extended ammo, always stocked. CE only makes ammo tradeable in a static constructor, after
    /// the game checks defs for errors, so <see cref="StockGenerator_SingleDef"/> would report it as unsellable. This
    /// asks at generation time instead, and stocks nothing if CE left the calibre untradeable.
    /// </summary>
    public class StockGenerator_CEAmmo : StockGenerator
    {
        public ThingDef thingDef;

        public override IEnumerable<string> ConfigErrors(TraderKindDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (thingDef == null)
                yield return "StockGenerator_CEAmmo needs a thingDef";
        }

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            if (!thingDef.tradeability.TraderCanSell())
                return Enumerable.Empty<Thing>();
            return StockGeneratorUtility.TryMakeForStock(thingDef, RandomCountOf(thingDef), faction);
        }

        public override bool HandlesThingDef(ThingDef def) => def == thingDef && def.tradeability != Tradeability.None;
    }
}
