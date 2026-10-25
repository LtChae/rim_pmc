using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>
    /// A drill session at a drill building (A) from a stand cell (B). Fills the Drill meter and trains the
    /// building's skill. Ends after the job duration, or, outside Drill hours, when the meter is full or a free-time session
    /// reaches the target. No shots are fired, so no ammo is used (also under Combat Extended).
    /// </summary>
    public class JobDriver_Drill : JobDriver
    {
        private const float TicksPerHour = 2500f;

        private DrillActivityExtension Ext => TargetThingA?.def.GetModExtension<DrillActivityExtension>();

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            DrillActivityExtension ext = Ext;
            if (ext == null)
                return false;
            if (!ext.Formation && !pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed))
                return false;
            return pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOnBurningImmobile(TargetIndex.A);
            this.FailOn(() => DrillRules.NeedOf(pawn) == null);
            yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);

            Toil drill = ToilMaker.MakeToil("Drill");
            drill.defaultCompleteMode = ToilCompleteMode.Delay;
            drill.defaultDuration = job.def.joyDuration > 0 ? job.def.joyDuration : 5000;
            drill.handlingFacing = true;
            drill.socialMode = RandomSocialMode.Off;
            drill.tickIntervalAction = DrillTick;
            yield return drill;
        }

        private void DrillTick(int delta)
        {
            pawn.rotationTracker.FaceCell(TargetA.Cell);
            DrillActivityExtension ext = Ext;
            Need_Drill need = DrillRules.NeedOf(pawn);
            if (ext == null || need == null)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            need.Gain(ext.drillPerHour * delta / TicksPerHour);
            if (ext.skill != null)
                pawn.skills?.Learn(ext.skill, ext.xpPerTick * delta);
            if (ext.restFallPerHour > 0f && pawn.needs?.rest != null)
                pawn.needs.rest.CurLevel -= ext.restFallPerHour * delta / TicksPerHour;

            // In Drill hours the session runs its full length, as meditation does: the meter caps but skills still train.
            if (DrillRules.InDrillHour(pawn))
                return;
            if (need.CurLevel >= JobGiver_Drill.FullLevel || !need.BelowTarget)
                EndJobWith(JobCondition.Succeeded);
        }
    }
}
