using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>
    /// Staff work at an operations table (A): produces staff hours for the unit's plans at
    /// Planning speed x the table's planning speed factor. Ends once every funded plan is full and nothing is drafted.
    /// </summary>
    public class JobDriver_StaffWork : JobDriver
    {
        private Building_OperationsTable Table => (Building_OperationsTable)job.targetA.Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed))
                return false;
            return pawn.ReserveSittableOrSpot(Table.InteractionCell, job, errorOnFailed);
        }

        /// <summary>Staff hours per tick for this worker at this table.</summary>
        public static float HoursPerTick(Pawn pawn, Thing table) =>
            pawn.GetStatValue(PMC_DefOf.PMC_PlanningSpeed) * table.GetStatValue(PMC_DefOf.PMC_PlanningSpeedFactor) / PlanManager.TicksPerStaffHour;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOnBurningImmobile(TargetIndex.A);
            this.FailOn(() => !PlanManager.CanDoStaffWork(pawn) || PlanManager.Current?.HasStaffWork != true);

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);

            Toil work = ToilMaker.MakeToil("StaffWork");
            work.handlingFacing = true;
            work.defaultCompleteMode = ToilCompleteMode.Never;
            work.activeSkill = () => SkillDefOf.Intellectual;
            work.tickIntervalAction = delta =>
            {
                pawn.rotationTracker.FaceTarget(TargetA);
                pawn.skills?.Learn(SkillDefOf.Intellectual, 0.07f * delta);
                pawn.skills?.Learn(SkillDefOf.Social, 0.04f * delta);
                PlanManager.Current?.AddStaffHours(pawn, HoursPerTick(pawn, Table) * delta);
            };
            work.WithProgressBar(TargetIndex.A, Progress);
            yield return work;
        }

        /// <summary>The draft's progress, or else the first plan's readiness.</summary>
        private static float Progress()
        {
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return 0f;
            if (manager.Draft != null)
                return manager.Draft.ProgressPercent;
            return manager.ActivePlans.Count > 0 ? manager.ActivePlans[0].ReadinessPercent : 0f;
        }
    }
}
