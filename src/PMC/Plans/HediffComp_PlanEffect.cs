using UnityEngine;
using RimWorld;
using Verse;

namespace PMC
{
    public class HediffCompProperties_PlanEffect : HediffCompProperties
    {
        public HediffCompProperties_PlanEffect()
        {
            compClass = typeof(HediffComp_PlanEffect);
        }
    }

    /// <summary>
    /// Keeps a plan hediff's severity at the plan's strength, and removes the hediff once no plan with it reaches
    /// this pawn (ended, lapsed, shelved, not a member, or away from the plan's ground).
    /// </summary>
    public class HediffComp_PlanEffect : HediffComp
    {
        private Plan Plan => PlanManager.Current?.PlanFor(parent.def, Pawn);

        public override bool CompShouldRemove => Plan == null;

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (!Pawn.IsHashIntervalTick(PlanManager.UpkeepInterval, delta))
                return;
            Plan plan = Plan;
            if (plan != null)
                parent.Severity = plan.tier.Severity();
        }

        public override string CompTipStringExtra
        {
            get
            {
                Plan plan = Plan;
                if (plan == null)
                    return null;
                string forContract = plan.quest != null ? "PMC_PlanForContract".Translate(plan.quest.name.Named("QUEST")).Resolve() + " " : "";
                return forContract + "PMC_PlanHediffTip".Translate(plan.tier.LabelCap().Named("TIER"),
                    plan.readinessDays.ToString("0.0").Named("READINESS"));
            }
        }
    }
}
