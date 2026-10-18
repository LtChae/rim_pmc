using System.Collections.Generic;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// A redeployment shuttle reaching the area. If the unit already has a base there, the shuttle lands on it.
    /// Otherwise it founds the new base on the spot, unless the tile can't be settled or the player is at their
    /// settlement limit: then everyone forms a caravan to settle within the area themselves. The shuttle itself
    /// always goes back to HQ.
    /// </summary>
    public class TransportersArrivalAction_PMCRedeploy : TransportersArrivalAction
    {
        public override bool GeneratesMap => true;

        public override bool ShouldUseLongEvent(List<ActiveTransporterInfo> pods, PlanetTile tile) => HomeAt(tile) == null && CanSettle(tile);

        private static MapParent HomeAt(PlanetTile tile)
        {
            MapParent parent = Find.WorldObjects.MapParentAt(tile);
            return parent != null && parent.HasMap && parent.Faction == Faction.OfPlayer ? parent : null;
        }

        public static bool CanSettle(PlanetTile tile) =>
            TileFinder.IsValidTileForNewSettlement(tile) && !SettleUtility.PlayerSettlementsCountLimitReached;

        public override void Arrived(List<ActiveTransporterInfo> transporters, PlanetTile tile)
        {
            MapParent home = HomeAt(tile);
            if (home != null)
            {
                Land(transporters, home.Map);
                return;
            }
            if (CanSettle(tile))
            {
                Settlement settlement = SettleUtility.AddNewHome(tile, Faction.OfPlayer);
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, Find.World.info.initialMapSize, null);
                Land(transporters, map);
                settlement.Notify_MyMapSettled(map);
                Find.LetterStack.ReceiveLetter("PMC_RedeploySettledLabel".Translate(), "PMC_RedeploySettledText".Translate(), LetterDefOf.PositiveEvent,
                    new LookTargets(map.Center, map), PMCFaction.Faction);
                return;
            }
            FormCaravan(transporters, tile);
        }

        /// <summary>The shuttles touch down near the center, unload and leave (vanilla's shuttle landing).</summary>
        private static void Land(List<ActiveTransporterInfo> transporters, Map map)
        {
            foreach (ActiveTransporterInfo transporter in transporters)
                TransportersArrivalActionUtility.DropShuttle(transporter, map, map.Center);
        }

        private static void FormCaravan(List<ActiveTransporterInfo> transporters, PlanetTile tile)
        {
            var pawns = new List<Pawn>();
            var goods = new List<Thing>();
            foreach (ActiveTransporterInfo transporter in transporters)
            {
                Thing shuttle = transporter.GetShuttle();
                if (shuttle != null && transporter.innerContainer.Contains(shuttle))
                    transporter.RemoveShuttle();
                foreach (Thing thing in transporter.innerContainer)
                {
                    if (thing is Pawn pawn)
                        pawns.Add(pawn);
                    else
                        goods.Add(thing);
                }
                transporter.innerContainer.RemoveAll(t => true);
                if (shuttle != null && !shuttle.Destroyed)
                    shuttle.Destroy();
            }
            if (!GenWorldClosest.TryFindClosestPassableTile(tile, out PlanetTile caravanTile))
                caravanTile = tile;
            if (pawns.Count == 0)
            {
                foreach (Thing thing in goods)
                    thing.Destroy();
                return;
            }
            Caravan caravan = CaravanMaker.MakeCaravan(pawns, Faction.OfPlayer, caravanTile, addToWorldPawnsIfNotAlready: true);
            foreach (Thing thing in goods)
                CaravanInventoryUtility.GiveThing(caravan, thing);
            var reason = new StringBuilder();
            if (SettleUtility.PlayerSettlementsCountLimitReached)
                reason.Append("CommandSettleFailReachedMaximumNumberOfBases".Translate());
            else
                TileFinder.IsValidTileForNewSettlement(tile, reason);
            Find.LetterStack.ReceiveLetter("PMC_RedeployCaravanLabel".Translate(), "PMC_RedeployCaravanText".Translate(reason.ToString().Named("REASON")),
                LetterDefOf.NeutralEvent, caravan, PMCFaction.Faction);
        }
    }
}
