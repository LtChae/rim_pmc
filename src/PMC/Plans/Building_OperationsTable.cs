using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The workstation for staff work. Officers produce staff hours here; the plans themselves are chosen and
    /// ordered in the Unit tab.
    /// </summary>
    public class Building_OperationsTable : Building
    {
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
            if (Faction != Faction.OfPlayer || !ServiceContract.Signed)
                yield break;
            yield return new Command_Action
            {
                defaultLabel = "PMC_CommandOpenUnitTab".Translate(),
                defaultDesc = "PMC_CommandOpenUnitTabDesc".Translate(),
                icon = TexCommand.SquadAttack,
                action = () => Find.MainTabsRoot.SetCurrentTab(PMC_DefOf.PMC_Unit)
            };
        }

        public override string GetInspectString()
        {
            var sb = new StringBuilder(base.GetInspectString());
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return sb.ToString();
            if (manager.Draft != null)
                sb.AppendInNewLine("PMC_PlanDrafting".Translate(manager.Draft.Label.Named("PLAN"), manager.Draft.ProgressPercent.ToStringPercent("0").Named("PROGRESS")));
            int inEffect = manager.ActivePlans.Count(manager.IsInEffect);
            sb.AppendInNewLine("PMC_PlansInEffect".Translate(inEffect.Named("COUNT"), manager.ActivePlans.Count.Named("ACTIVE"), manager.Slots.Named("SLOTS")));
            return sb.ToString();
        }
    }
}
