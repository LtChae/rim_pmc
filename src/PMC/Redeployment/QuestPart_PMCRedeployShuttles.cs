using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Company shuttles for a redeployment. On the signal they land at the base and wait; the player loads whoever
    /// and whatever should come (followers, prisoners, animals and goods included), then lifts off for the area.
    /// After the wait they lift off with whatever is aboard. If the order ends while they still wait, they unload
    /// and leave.
    /// </summary>
    public class QuestPart_PMCRedeployShuttles : QuestPart
    {
        public const string ShuttleTag = "PMCRedeployShuttle";

        public string inSignal;
        public MapParent mapParent;
        public WorldObject_PMCAssemblyArea area;
        public int waitTicks;
        public int pawnsPerShuttle = 8;
        public int maxShuttles = 4;
        /// <summary>The waiting job each shuttle runs (null: the redeployment's). Rotating Out uses its own.</summary>
        public ShipJobDef waitJob;
        public string letterLabelKey = "PMC_RedeployShuttlesLabel";
        public string letterTextKey = "PMC_RedeployShuttlesText";
        private List<TransportShip> ships = new List<TransportShip>();

        public IReadOnlyList<TransportShip> Ships => ships;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag == inSignal && ships.Count == 0)
                Send();
        }

        /// <summary>One shuttle per few colonists on the base, plus one for cargo.</summary>
        public int ShuttleCount(Map map) =>
            Mathf.Clamp(Mathf.CeilToInt(map.mapPawns.FreeColonistsSpawnedCount / (float)Mathf.Max(1, pawnsPerShuttle)) + 1, 1, Mathf.Max(1, maxShuttles));

        public void Send()
        {
            Map map = mapParent?.Map;
            // Redeployment shuttles fly to the area; others (Rotating Out) need no destination.
            if (map == null || waitJob == null && (area == null || !area.Spawned))
            {
                Messages.Message("PMC_RedeployShuttlesNoBase".Translate(), MessageTypeDefOf.NegativeEvent);
                return;
            }
            int count = ShuttleCount(map);
            int departTick = Find.TickManager.TicksGame + waitTicks;
            var cells = new List<IntVec3>();
            for (int i = 0; i < count; i++)
            {
                Thing shuttle = ThingMaker.MakeThing(ThingDefOf.Shuttle);
                CompShuttle comp = shuttle.TryGetComp<CompShuttle>();
                // A permit-style shuttle takes any of the player's pawns and any goods.
                comp.permitShuttle = true;
                comp.acceptChildren = true;
                QuestUtility.AddQuestTag(ref shuttle.questTags, "Quest" + quest.id + "." + ShuttleTag);
                TransportShip ship = TransportShipMaker.MakeTransportShip(TransportShipDefOf.Ship_Shuttle, null, shuttle);
                ship.ArriveAt(LandingCell(map, cells), mapParent);
                var wait = (ShipJob_PMCRedeployWait)ShipJobMaker.MakeShipJob(waitJob ?? PMC_DefOf.PMC_RedeployWait);
                wait.destinationTile = area?.Tile ?? PlanetTile.Invalid;
                wait.departTick = departTick;
                wait.quest = quest;
                ship.AddJob(wait);
                ships.Add(ship);
            }
            Find.LetterStack.ReceiveLetter(letterLabelKey.Translate(), letterTextKey.Translate(count.Named("COUNT"),
                (waitTicks / (float)GenDate.TicksPerDay).ToString("0.#").Named("DAYS")), LetterDefOf.PositiveEvent, new LookTargets(ships.Select(s => s.shipThing)), PMCFaction.Faction, quest);
        }

        /// <summary>A landing spot clear of the shuttles already coming down.</summary>
        private static IntVec3 LandingCell(Map map, List<IntVec3> taken)
        {
            IntVec3 best = DropCellFinder.GetBestShuttleLandingSpot(map, Faction.OfPlayer);
            if (taken.Count > 0 && !CellFinder.TryFindRandomCellNear(best, map, 30,
                    c => RoyalTitlePermitWorker_CallShuttle.ShuttleCanLandHere(c, map).Accepted && taken.All(t => t.DistanceTo(c) > 8f), out best))
                best = IntVec3.Invalid;
            if (best.IsValid)
                taken.Add(best);
            return best;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_References.Look(ref mapParent, "mapParent");
            Scribe_References.Look(ref area, "area");
            Scribe_Values.Look(ref waitTicks, "waitTicks");
            Scribe_Values.Look(ref pawnsPerShuttle, "pawnsPerShuttle", 8);
            Scribe_Values.Look(ref maxShuttles, "maxShuttles", 4);
            Scribe_Defs.Look(ref waitJob, "waitJob");
            Scribe_Values.Look(ref letterLabelKey, "letterLabelKey", "PMC_RedeployShuttlesLabel");
            Scribe_Values.Look(ref letterTextKey, "letterTextKey", "PMC_RedeployShuttlesText");
            Scribe_Collections.Look(ref ships, "ships", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (ships == null)
                    ships = new List<TransportShip>();
                ships.RemoveAll(s => s == null);
            }
        }
    }
}
