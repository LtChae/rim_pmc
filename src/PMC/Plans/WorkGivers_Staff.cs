using RimWorld;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>Shared checks for staff work at an operations table: officers only, table usable.</summary>
    public abstract class WorkGiver_StaffWork : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(PMC_DefOf.PMC_OperationsTable);

        public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

        public override bool Prioritized => true;

        protected abstract JobDef StaffJob { get; }

        protected bool TableUsable(Pawn pawn, Thing t, bool forced)
        {
            if (!(t is Building_OperationsTable) || t.IsForbidden(pawn) || t.IsBurning())
                return false;
            return pawn.CanReserve(t, 1, -1, null, forced) && pawn.CanReserveSittableOrSpot(t.InteractionCell, forced);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false) => JobMaker.MakeJob(StaffJob, t);

        public override float GetPriority(Pawn pawn, TargetInfo t) => -pawn.Position.DistanceToSquared(t.Cell);
    }

    /// <summary>An officer with a free plan slot drafts the plan ordered at a table.</summary>
    public class WorkGiver_DraftPlan : WorkGiver_StaffWork
    {
        protected override JobDef StaffJob => PMC_DefOf.PMC_DraftPlan;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            PlanManager manager = PlanManager.Current;
            return manager == null || !manager.HasFreePlanSlot(pawn);
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!(t is Building_OperationsTable table) || table.orderedPlan == null)
                return false;
            if (!table.CanOrderStillStand())
                return false;
            return TableUsable(pawn, t, forced);
        }
    }

    /// <summary>A backer whose plan is due for review reviews it at any table.</summary>
    public class WorkGiver_ReviewPlan : WorkGiver_StaffWork
    {
        protected override JobDef StaffJob => PMC_DefOf.PMC_ReviewPlan;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            PlanManager manager = PlanManager.Current;
            return manager == null || !Membership.IsOfficer(pawn) || !manager.AnyReviewWantedBy(pawn);
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false) => TableUsable(pawn, t, forced);
    }
}
