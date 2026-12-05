using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>
    /// An officer analyzes a stack of Intel (A): carries the whole stack to a seat (C; B is the operations table or
    /// chair, if any), works through it item by item, and the stack goes into the campaign's Intel pool.
    /// </summary>
    public class JobDriver_AnalyzeIntel : JobDriver
    {
        private int totalTicks;
        private int doneTicks;

        /// <summary>Makes the order for <paramref name="pawn"/> to analyze <paramref name="intel"/>, picking a seat.</summary>
        public static Job MakeJob(Pawn pawn, Thing intel)
        {
            FindSeat(pawn, out Thing seat, out IntVec3 cell);
            Job job = JobMaker.MakeJob(PMC_DefOf.PMC_AnalyzeIntelJob, intel, seat, cell.IsValid ? cell : intel.Position);
            job.count = intel.stackCount;
            return job;
        }

        /// <summary>
        /// Where to work: an operations table's seat first, then any free chair nearby, else wherever the Intel lies
        /// (no seat).
        /// </summary>
        public static void FindSeat(Pawn pawn, out Thing seat, out IntVec3 cell)
        {
            seat = null;
            cell = IntVec3.Invalid;
            Map map = pawn.Map;
            if (map == null)
                return;
            Thing table = Building_OperationsTable.AllTables().Where(t => t.Map == map && !t.IsForbidden(pawn) && !t.IsBurning()
                    && pawn.CanReserveSittableOrSpot(t.InteractionCell) && pawn.CanReach(t.InteractionCell, PathEndMode.OnCell, Danger.Some))
                .OrderBy(t => t.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
            if (table != null)
            {
                seat = table;
                cell = table.InteractionCell;
                return;
            }
            Thing chair = GenClosest.ClosestThingReachable(pawn.Position, map, ThingRequest.ForGroup(ThingRequestGroup.BuildingArtificial), PathEndMode.OnCell,
                TraverseParms.For(pawn), 40f, t => t.def.building?.isSittable == true && t.Faction == Faction.OfPlayer && !t.IsForbidden(pawn)
                    && pawn.CanReserveSittableOrSpot(t.Position));
            if (chair != null)
            {
                seat = chair;
                cell = chair.Position;
            }
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed))
                return false;
            if (job.targetB.HasThing && !pawn.ReserveSittableOrSpot(job.targetC.Cell, job, errorOnFailed))
                return false;
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => !Membership.IsOfficer(pawn));

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch).FailOnDespawnedNullOrForbidden(TargetIndex.A);
            yield return Toils_Haul.StartCarryThing(TargetIndex.A).FailOnDestroyedNullOrForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoCell(TargetIndex.C, PathEndMode.OnCell);

            Toil work = ToilMaker.MakeToil("AnalyzeIntel");
            work.initAction = () =>
            {
                Thing carried = pawn.carryTracker.CarriedThing;
                totalTicks = Mathf.Max(1, CampaignManager.Def.analyzeTicksPerItem * (carried?.stackCount ?? 1));
                doneTicks = 0;
            };
            work.handlingFacing = true;
            work.defaultCompleteMode = ToilCompleteMode.Never;
            work.activeSkill = () => SkillDefOf.Intellectual;
            work.tickIntervalAction = delta =>
            {
                if (job.targetB.HasThing)
                    pawn.rotationTracker.FaceTarget(job.targetB);
                pawn.skills?.Learn(SkillDefOf.Intellectual, 0.05f * delta);
                doneTicks += delta;
                if (doneTicks >= totalTicks)
                    ReadyForNextToil();
            };
            work.FailOn(() => pawn.carryTracker.CarriedThing?.def != PMC_DefOf.PMC_Intel);
            work.WithProgressBar(TargetIndex.C, () => doneTicks / (float)Mathf.Max(1, totalTicks));
            yield return work;

            yield return Toils_General.Do(() =>
            {
                Thing carried = pawn.carryTracker.CarriedThing;
                if (carried?.def != PMC_DefOf.PMC_Intel)
                    return;
                int count = carried.stackCount;
                carried.Destroy();
                CampaignManager.Current?.AddIntel(count);
                Messages.Message("PMC_IntelAnalyzed".Translate(pawn.Named("PAWN"), count.Named("COUNT"), (CampaignManager.Current?.Pool ?? 0).Named("POOL")),
                    pawn, MessageTypeDefOf.PositiveEvent, historical: false);
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref totalTicks, "totalTicks");
            Scribe_Values.Look(ref doneTicks, "doneTicks");
        }
    }

    /// <summary>Right-click order on an Intel stack: officers analyze it; anyone else is told why not.</summary>
    public class FloatMenuOptionProvider_AnalyzeIntel : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;

        protected override bool Undrafted => true;

        protected override bool Multiselect => false;

        protected override bool RequiresManipulation => true;

        protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
        {
            if (clickedThing.def != PMC_DefOf.PMC_Intel || !ServiceContract.Signed)
                return null;
            Pawn pawn = context.FirstSelectedPawn;
            string label = "PMC_AnalyzeIntel".Translate(clickedThing.stackCount.Named("COUNT"));
            if (!Membership.IsOfficer(pawn))
                return new FloatMenuOption(label + ": " + "PMC_AnalyzeIntelOfficersOnly".Translate(), null);
            if (!pawn.CanReach(clickedThing, PathEndMode.ClosestTouch, Danger.Deadly))
                return new FloatMenuOption(label + ": " + "NoPath".Translate().CapitalizeFirst(), null);
            if (!pawn.CanReserve(clickedThing))
                return new FloatMenuOption(label + ": " + "Reserved".Translate().CapitalizeFirst(), null);
            return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label,
                () => pawn.jobs.TryTakeOrderedJob(JobDriver_AnalyzeIntel.MakeJob(pawn, clickedThing), JobTag.Misc)), pawn, clickedThing);
        }
    }
}
