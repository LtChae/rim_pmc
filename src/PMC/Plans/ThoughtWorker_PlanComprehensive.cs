using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Active while the member carries the thought's plan hediff at the comprehensive tier.</summary>
    public class ThoughtWorker_PlanComprehensive : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            Hediff hediff = p.health?.hediffSet.GetFirstHediffOfDef(def.hediff);
            return hediff != null && hediff.CurStageIndex >= (int)PlanTier.Comprehensive;
        }
    }
}
