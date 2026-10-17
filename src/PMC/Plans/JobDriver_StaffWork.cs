using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>
    /// Staff work at an operations table (A): drafting the ordered plan (job PMC_DraftPlan) or reviewing the
    /// officer's own plans (job PMC_ReviewPlan). Work speed comes from Intellectual and Social.
    /// </summary>
    public class JobDriver_StaffWork : JobDriver
    {
        private float reviewProgress;

        private Building_OperationsTable Table => (Building_OperationsTable)job.targetA.Thing;

        private bool Reviewing => job.def == PMC_DefOf.PMC_ReviewPlan;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed))
                return false;
            return pawn.ReserveSittableOrSpot(Table.InteractionCell, job, errorOnFailed);
        }

        /// <summary>Work per tick: ~0.5 for an unskilled officer, ~1 at skill 10, ~1.5 at skill 20.</summary>
        public static float WorkRate(Pawn pawn)
        {
            if (pawn.skills == null)
                return 0.5f;
            float avg = (pawn.skills.GetSkill(SkillDefOf.Intellectual).Level + pawn.skills.GetSkill(SkillDefOf.Social).Level) / 2f;
            return 0.5f + avg * 0.05f;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOnBurningImmobile(TargetIndex.A);
            this.FailOn(() => !Membership.IsOfficer(pawn));
            if (Reviewing)
                this.FailOn(() => PlanManager.Current == null || !PlanManager.Current.AnyReviewWantedBy(pawn));
            else
                this.FailOn(() => !Table.CanOrderStillStand() || PlanManager.Current?.HasFreePlanSlot(pawn) != true);

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);

            Toil work = ToilMaker.MakeToil("StaffWork");
            work.handlingFacing = true;
            work.defaultCompleteMode = ToilCompleteMode.Never;
            work.activeSkill = () => Reviewing ? SkillDefOf.Social : SkillDefOf.Intellectual;
            work.tickIntervalAction = delta =>
            {
                pawn.rotationTracker.FaceTarget(TargetA);
                float amount = WorkRate(pawn) * delta;
                if (Reviewing)
                {
                    pawn.skills?.Learn(SkillDefOf.Social, 0.05f * delta);
                    reviewProgress += amount;
                    if (reviewProgress >= ReviewWorkNeeded())
                    {
                        PlanManager.Current?.Review(pawn);
                        ReadyForNextToil();
                    }
                }
                else
                {
                    pawn.skills?.Learn(SkillDefOf.Intellectual, 0.08f * delta);
                    Table.DoDraftWork(pawn, amount);
                    if (Table.orderedPlan == null)
                        ReadyForNextToil();
                }
            };
            work.WithProgressBar(TargetIndex.A, () => Reviewing ? reviewProgress / ReviewWorkNeeded() : Table.ProgressPercent);
            yield return work;
        }

        private float ReviewWorkNeeded()
        {
            float most = 0f;
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return 1f;
            foreach (Plan plan in manager.ActivePlans)
            {
                if (plan.backer == pawn && plan.ReviewWanted && plan.def.reviewWork > most)
                    most = plan.def.reviewWork;
            }
            return most > 0f ? most : 1f;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref reviewProgress, "reviewProgress");
        }
    }
}
