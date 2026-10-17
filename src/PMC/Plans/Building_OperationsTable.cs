using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Where officers draft and review plans. The player orders a plan type here; an officer then drafts it as
    /// staff work, and becomes its backer.
    /// </summary>
    public class Building_OperationsTable : Building
    {
        public PlanDef orderedPlan;
        public float progress;

        /// <summary>The contract an ordered operation order is for.</summary>
        public Quest orderedQuest;

        public float ProgressPercent => orderedPlan == null ? 0f : progress / orderedPlan.workAmount;

        /// <summary>Why this plan type can't be ordered here now, or Accepted.</summary>
        public AcceptanceReport CanOrder(PlanDef def)
        {
            if (PlanManager.Current?.ActivePlan(def) != null)
                return "PMC_PlanAlreadyActive".Translate();
            foreach (Building_OperationsTable table in AllTables())
            {
                if (table.orderedPlan == def)
                    return "PMC_PlanAlreadyOrdered".Translate();
            }
            if (def.boundToContract && !OperationOrder.EligibleQuests().Any())
                return "PMC_PlanNoContract".Translate();
            return true;
        }

        /// <summary>
        /// The order is still worth drafting: no plan of that type became active meanwhile, and an operation
        /// order's contract is still running.
        /// </summary>
        public bool CanOrderStillStand() => orderedPlan != null && PlanManager.Current?.ActivePlan(orderedPlan) == null
            && (!orderedPlan.boundToContract || OperationOrder.Eligible(orderedQuest));

        public void Order(PlanDef def, Quest quest = null)
        {
            orderedPlan = def;
            orderedQuest = def.boundToContract ? quest : null;
            progress = 0f;
        }

        public void CancelOrder()
        {
            orderedPlan = null;
            orderedQuest = null;
            progress = 0f;
        }

        /// <summary>Adds staff work; on completion the plan starts with this officer as backer.</summary>
        public void DoDraftWork(Pawn officer, float amount)
        {
            if (orderedPlan == null)
                return;
            progress += amount;
            if (progress < orderedPlan.workAmount)
                return;
            PlanDef def = orderedPlan;
            Quest quest = orderedQuest;
            CancelOrder();
            PlanManager.Current?.Start(def, officer, quest);
        }

        public static IEnumerable<Building_OperationsTable> AllTables()
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Building building in map.listerBuildings.AllBuildingsColonistOfDef(PMC_DefOf.PMC_OperationsTable))
                {
                    if (building is Building_OperationsTable table)
                        yield return table;
                }
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
                yield return gizmo;
            if (Faction != Faction.OfPlayer)
                yield break;

            yield return new Command_Action
            {
                defaultLabel = "PMC_CommandDraftPlan".Translate(),
                defaultDesc = "PMC_CommandDraftPlanDesc".Translate(),
                icon = TexCommand.SquadAttack,
                action = () => Find.WindowStack.Add(new FloatMenu(PlanOptions()))
            };
            if (orderedPlan != null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "PMC_CommandCancelPlanOrder".Translate(orderedPlan.label.Named("PLAN")),
                    icon = TexCommand.ClearPrioritizedWork,
                    action = CancelOrder
                };
            }
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                yield break;
            foreach (Plan plan in manager.ActivePlans.ToList())
            {
                yield return new Command_Action
                {
                    defaultLabel = "PMC_CommandCancelPlan".Translate(plan.def.label.Named("PLAN")),
                    defaultDesc = "PMC_CommandCancelPlanDesc".Translate(),
                    icon = TexCommand.ClearPrioritizedWork,
                    action = () => manager.End(plan, "PMC_PlanEnded_Cancelled")
                };
            }
        }

        private List<FloatMenuOption> PlanOptions()
        {
            var options = new List<FloatMenuOption>();
            foreach (PlanDef def in DefDatabase<PlanDef>.AllDefsListForReading)
            {
                AcceptanceReport report = CanOrder(def);
                if (report.Accepted && def.boundToContract)
                {
                    // One option per contract the order could be drafted for.
                    foreach (Quest quest in OperationOrder.EligibleQuests())
                        options.Add(new FloatMenuOption(def.LabelCap + ": " + quest.name, () => Order(def, quest)));
                }
                else if (report.Accepted)
                    options.Add(new FloatMenuOption(def.LabelCap, () => Order(def)));
                else
                    options.Add(new FloatMenuOption(def.LabelCap + " (" + report.Reason + ")", null));
            }
            return options;
        }

        public override string GetInspectString()
        {
            var sb = new StringBuilder(base.GetInspectString());
            if (orderedPlan != null)
                sb.AppendInNewLine("PMC_PlanDrafting".Translate(PlanLabel(orderedPlan, orderedQuest).Named("PLAN"), ProgressPercent.ToStringPercent("0").Named("PROGRESS")));
            PlanManager manager = PlanManager.Current;
            if (manager != null)
            {
                int now = Find.TickManager.TicksGame;
                foreach (Plan plan in manager.ActivePlans)
                {
                    string review = plan.DaysOverdue > 0f
                        ? "PMC_PlanReviewOverdue".Translate().Resolve()
                        : "PMC_PlanReviewIn".Translate((plan.ReviewDueTick - now).ToStringTicksToPeriod().Named("TIME")).Resolve();
                    sb.AppendInNewLine("PMC_PlanActiveLine".Translate(PlanLabel(plan.def, plan.quest).Named("PLAN"), (plan.backer?.LabelShort ?? "?").Named("PAWN"),
                        plan.Strength.ToStringPercent("0").Named("STRENGTH"), review.Named("REVIEW")));
                }
            }
            return sb.ToString();
        }

        /// <summary>The plan's label, with its contract for an operation order.</summary>
        public static string PlanLabel(PlanDef def, Quest quest) =>
            def.boundToContract && quest != null ? def.LabelCap + " (" + quest.name + ")" : def.LabelCap.ToString();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref orderedPlan, "orderedPlan");
            Scribe_Values.Look(ref progress, "progress");
            Scribe_References.Look(ref orderedQuest, "orderedQuest");
        }
    }
}
