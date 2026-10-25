using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Warns while any active plan is out of effect: lapsed for lack of staff hours, or shelved past the slot line.</summary>
    public class Alert_PlanLapsed : Alert
    {
        private readonly List<Plan> lapsed = new List<Plan>();

        public Alert_PlanLapsed()
        {
            defaultLabel = "PMC_AlertPlanLapsed".Translate();
            defaultPriority = AlertPriority.Medium;
        }

        private void Refresh()
        {
            lapsed.Clear();
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return;
            foreach (Plan plan in manager.ActivePlans)
            {
                if (!manager.IsInEffect(plan))
                    lapsed.Add(plan);
            }
        }

        public override AlertReport GetReport()
        {
            Refresh();
            return lapsed.Count > 0 ? AlertReport.Active : AlertReport.Inactive;
        }

        protected override void OnClick() => Find.MainTabsRoot.SetCurrentTab(PMC_DefOf.PMC_Unit);

        public override TaggedString GetExplanation()
        {
            PlanManager manager = PlanManager.Current;
            var lines = new StringBuilder();
            foreach (Plan plan in lapsed)
            {
                string state = manager != null && manager.IsShelved(plan) ? "PMC_PlanStateShelved".Translate() : "PMC_PlanStateLapsed".Translate();
                lines.AppendLine("  - " + plan.Label + " (" + state + ")");
            }
            return "PMC_AlertPlanLapsedDesc".Translate(lines.ToString().TrimEndNewlines().Named("LIST"));
        }
    }
}
