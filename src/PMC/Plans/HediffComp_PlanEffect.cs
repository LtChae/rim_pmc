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
    /// Keeps a plan hediff's severity at the plan's strength, and removes the hediff once the plan has ended
    /// or no longer reaches this pawn (not a member, or away from home for a home-only plan).
    /// </summary>
    public class HediffComp_PlanEffect : HediffComp
    {
        private Plan Plan => PlanManager.Current?.PlanWithHediff(parent.def);

        public override bool CompShouldRemove => !PlanManager.Applies(Plan, Pawn);

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (!Pawn.IsHashIntervalTick(PlanManager.UpkeepInterval, delta))
                return;
            Plan plan = Plan;
            if (plan != null)
                parent.Severity = Mathf.Max(plan.Strength, 0.001f);
        }

        public override string CompTipStringExtra
        {
            get
            {
                Plan plan = Plan;
                if (plan == null)
                    return null;
                string forContract = plan.quest != null ? "PMC_PlanForContract".Translate(plan.quest.name.Named("QUEST")).Resolve() + " " : "";
                return forContract + "PMC_PlanHediffTip".Translate((plan.backer?.LabelShort ?? "?").Named("PAWN"),
                    plan.Strength.ToStringPercent("0").Named("STRENGTH"),
                    (plan.endTick - Find.TickManager.TicksGame).ToStringTicksToPeriod().Named("LEFT"));
            }
        }
    }
}
