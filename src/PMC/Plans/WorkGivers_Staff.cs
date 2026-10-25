using RimWorld;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>
    /// Staff work at an operations table on a home map, by officers (or the acting commander), only while the
    /// unit's plans want it. Unlike research, there isn't always work to do.
    /// </summary>
    public class WorkGiver_StaffWork : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(PMC_DefOf.PMC_OperationsTable);

        public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

        public override bool Prioritized => true;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            PlanManager manager = PlanManager.Current;
            if (manager == null || !PlanManager.CanDoStaffWork(pawn) || pawn.MapHeld?.IsPlayerHome != true)
                return true;
            return forced ? !manager.HasStaffWork : !manager.WantsStaffWork;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!(t is Building_OperationsTable) || t.IsForbidden(pawn) || t.IsBurning())
                return false;
            return pawn.CanReserve(t, 1, -1, null, forced) && pawn.CanReserveSittableOrSpot(t.InteractionCell, forced);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false) => JobMaker.MakeJob(PMC_DefOf.PMC_StaffWorkJob, t);

        public override float GetPriority(Pawn pawn, TargetInfo t) => -pawn.Position.DistanceToSquared(t.Cell);
    }
}
