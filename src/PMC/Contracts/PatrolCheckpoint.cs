using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// An empty patrol waypoint. There is nothing to fight, so it resolves on the world map with no map generated:
    /// the first player caravan on its tile (arrived, formed there from pods, or passing through) sweeps it, which
    /// sends "Swept" with the caravan, then it disappears. Looks the same as a waypoint site, so the patrol can't tell
    /// in advance which waypoints are empty.
    /// </summary>
    public class PatrolCheckpoint : WorldObject
    {
        public const string SweptSignal = "Swept";

        public void Sweep(Caravan caravan)
        {
            if (Destroyed || caravan == null)
                return;
            QuestUtility.SendQuestTargetSignals(questTags, SweptSignal, this.Named("SUBJECT"), caravan.Named("CARAVAN"));
            Messages.Message("PMC_WaypointSwept".Translate(caravan.Label.Named("CARAVAN")), caravan, MessageTypeDefOf.PositiveEvent);
            Destroy();
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (this.IsHashIntervalTick(60, delta))
                Sweep(Find.WorldObjects.PlayerControlledCaravanAt(Tile));
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
        {
            foreach (FloatMenuOption option in base.GetFloatMenuOptions(caravan))
                yield return option;
            foreach (FloatMenuOption option in CaravanArrivalAction_PMCSweepCheckpoint.GetFloatMenuOptions(caravan, this))
                yield return option;
        }
    }

    /// <summary>Travel to an empty patrol waypoint and sweep it on arrival.</summary>
    public class CaravanArrivalAction_PMCSweepCheckpoint : CaravanArrivalAction
    {
        private PatrolCheckpoint checkpoint;

        public override string Label => "PMC_SweepWaypoint".Translate(checkpoint.Label);

        public override string ReportString => "CaravanVisiting".Translate(checkpoint.Label);

        public CaravanArrivalAction_PMCSweepCheckpoint()
        {
        }

        public CaravanArrivalAction_PMCSweepCheckpoint(PatrolCheckpoint checkpoint)
        {
            this.checkpoint = checkpoint;
        }

        public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile)
        {
            FloatMenuAcceptanceReport report = base.StillValid(caravan, destinationTile);
            if (!report)
                return report;
            if (checkpoint != null && checkpoint.Tile != destinationTile)
                return false;
            return CanSweep(checkpoint);
        }

        public override void Arrived(Caravan caravan) => checkpoint.Sweep(caravan);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref checkpoint, "checkpoint");
        }

        public static FloatMenuAcceptanceReport CanSweep(PatrolCheckpoint checkpoint) => checkpoint != null && checkpoint.Spawned;

        public static IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan, PatrolCheckpoint checkpoint)
        {
            return CaravanArrivalActionUtility.GetFloatMenuOptions(() => CanSweep(checkpoint),
                () => new CaravanArrivalAction_PMCSweepCheckpoint(checkpoint), "PMC_SweepWaypoint".Translate(checkpoint.Label),
                caravan, checkpoint.Tile, checkpoint);
        }
    }
}
