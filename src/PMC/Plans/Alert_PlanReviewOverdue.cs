using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Warns while a plan is past its review date and weakening. Clicking jumps to the backers.</summary>
    public class Alert_PlanReviewOverdue : Alert
    {
        private readonly List<Plan> overdue = new List<Plan>();
        private readonly List<Pawn> backers = new List<Pawn>();

        public Alert_PlanReviewOverdue()
        {
            defaultLabel = "PMC_AlertPlanReviewOverdue".Translate();
            defaultPriority = AlertPriority.Medium;
        }

        private void Refresh()
        {
            overdue.Clear();
            backers.Clear();
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return;
            foreach (Plan plan in manager.ActivePlans)
            {
                if (plan.DaysOverdue <= 0f)
                    continue;
                overdue.Add(plan);
                if (plan.backer != null && plan.backer.Spawned && !backers.Contains(plan.backer))
                    backers.Add(plan.backer);
            }
        }

        public override AlertReport GetReport()
        {
            Refresh();
            if (overdue.Count == 0)
                return AlertReport.Inactive;
            return backers.Count > 0 ? AlertReport.CulpritsAre(backers) : AlertReport.Active;
        }

        public override TaggedString GetExplanation()
        {
            var lines = new StringBuilder();
            foreach (Plan plan in overdue)
                lines.AppendLine("  - " + "PMC_AlertPlanReviewOverdueLine".Translate(plan.def.LabelCap.Named("PLAN"),
                    (plan.backer?.LabelShort ?? "?").Named("PAWN"), plan.Strength.ToStringPercent("0").Named("STRENGTH")).Resolve());
            return "PMC_AlertPlanReviewOverdueDesc".Translate(lines.ToString().TrimEndNewlines().Named("LIST"));
        }
    }
}
