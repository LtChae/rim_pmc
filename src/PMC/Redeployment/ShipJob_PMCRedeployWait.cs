using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// A company shuttle waiting at the base during a redeployment. "Lift off" sends every loaded redeployment
    /// shuttle on the map to the area (empty ones return to HQ). At the departure tick it goes on its own, and when
    /// the order ends it unloads and leaves.
    /// Replaces vanilla's wait gizmos: their send button would fly off with no destination and lose the contents.
    /// </summary>
    public class ShipJob_PMCRedeployWait : ShipJob_Wait
    {
        public PlanetTile destinationTile = PlanetTile.Invalid;
        public int departTick = -1;

        /// <summary>The order these shuttles serve; they leave once it is no longer running.</summary>
        public Quest quest;

        protected override bool ShouldEnd => false;

        public override bool HasDestination => destinationTile.Valid;

        private bool Loaded => transportShip.TransporterComp.innerContainer.Any;

        public override IEnumerable<Gizmo> GetJobGizmos()
        {
            var liftOff = new Command_Action
            {
                defaultLabel = "PMC_RedeployLiftOff".Translate(),
                defaultDesc = "PMC_RedeployLiftOffDesc".Translate(),
                icon = SendCommandTex,
                alsoClickIfOtherInGroupClicked = false,
                action = () =>
                {
                    foreach (ShipJob_PMCRedeployWait job in WaitingOnMap(transportShip.shipThing.Map))
                        job.SendAway();
                }
            };
            if (!WaitingOnMap(transportShip.shipThing.Map).Any(j => j.Loaded))
                liftOff.Disable("PMC_RedeployLiftOffEmpty".Translate());
            yield return liftOff;
        }

        /// <summary>The redeployment shuttles waiting on a map.</summary>
        public static List<ShipJob_PMCRedeployWait> WaitingOnMap(Map map)
        {
            var jobs = new List<ShipJob_PMCRedeployWait>();
            if (map == null)
                return jobs;
            foreach (TransportShip ship in Find.TransportShipManager.AllTransportShips)
            {
                if (ship.ShipExistsAndIsSpawned && ship.shipThing.Map == map && ship.curJob is ShipJob_PMCRedeployWait job)
                    jobs.Add(job);
            }
            return jobs;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!transportShip.ShipExistsAndIsSpawned)
                return;
            if (quest != null && quest.State != QuestState.Ongoing)
            {
                // The order is over (met another way, failed or cancelled): put everything down and go home.
                transportShip.ForceJob(ShipJobDefOf.Unload);
                transportShip.AddJob(ShipJobDefOf.FlyAway);
            }
            else if (departTick >= 0 && Find.TickManager.TicksGame >= departTick)
                SendAway();
        }

        /// <summary>Loaded: fly to the area and settle there. Empty: back to HQ.</summary>
        protected override void SendAway()
        {
            var flyAway = (ShipJob_FlyAway)ShipJobMaker.MakeShipJob(ShipJobDefOf.FlyAway);
            if (Loaded && destinationTile.Valid)
            {
                flyAway.destinationTile = destinationTile;
                flyAway.arrivalAction = new TransportersArrivalAction_PMCRedeploy();
                flyAway.dropMode = TransportShipDropMode.None;
            }
            transportShip.SetNextJob(flyAway);
            transportShip.TryGetNextJob();
        }

        public override string ShipThingExtraInspectString()
        {
            if (departTick < 0)
                return null;
            return "PMC_RedeployShuttleDeparts".Translate((departTick - Find.TickManager.TicksGame).ToStringTicksToPeriod().Named("TIME"));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref destinationTile, "destinationTile");
            Scribe_Values.Look(ref departTick, "departTick", -1);
            Scribe_References.Look(ref quest, "quest");
        }
    }
}
