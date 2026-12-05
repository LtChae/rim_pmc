using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Unit ceremonies are held at the colors, and only while they fly under open sky.</summary>
    public class RitualObligationTargetWorker_UnitColors : RitualObligationTargetWorker_ThingDef
    {
        public RitualObligationTargetWorker_UnitColors()
        {
        }

        public RitualObligationTargetWorker_UnitColors(RitualObligationTargetFilterDef def) : base(def)
        {
        }

        protected override RitualTargetUseReport CanUseTargetInternal(TargetInfo target, RitualObligation obligation)
        {
            RitualTargetUseReport report = base.CanUseTargetInternal(target, obligation);
            if (!report.canUse)
                return report;
            AcceptanceReport can = target.Thing.TryGetComp<CompUnitColors>()?.CanUseNow ?? true;
            if (!can.Accepted)
                return can.Reason ?? "";
            // Say so on the gizmo rather than let the dialog report that no camp follower is available.
            if (parent?.def == PMC_DefOf.PMC_Enlistment && !Capacity.HasFreeSlot())
                return "PMC_Enlist_NoCapacity".Translate(Capacity.Used().Named("USED"), Capacity.Total().Named("TOTAL")).Resolve();
            return true;
        }
    }
}
