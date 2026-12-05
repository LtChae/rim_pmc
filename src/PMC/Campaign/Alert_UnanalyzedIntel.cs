using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Warns while Intel lies unanalyzed on a home map and the campaign's next stage still needs Intel.</summary>
    public class Alert_UnanalyzedIntel : Alert
    {
        private readonly List<Thing> stacks = new List<Thing>();

        public Alert_UnanalyzedIntel()
        {
            defaultLabel = "PMC_AlertUnanalyzedIntel".Translate();
            defaultPriority = AlertPriority.Medium;
        }

        /// <summary>Spawned Intel stacks on the player's home maps.</summary>
        public static IEnumerable<Thing> HomeStacks()
        {
            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome)
                    continue;
                foreach (Thing thing in map.listerThings.ThingsOfDef(PMC_DefOf.PMC_Intel))
                    yield return thing;
            }
        }

        public override AlertReport GetReport()
        {
            stacks.Clear();
            CampaignManager manager = CampaignManager.Current;
            if (manager == null || !ServiceContract.Signed || !manager.InCampaign || manager.StageUnlocked || manager.Pool >= manager.CurrentCost)
                return AlertReport.Inactive;
            stacks.AddRange(HomeStacks());
            return stacks.Count > 0 ? AlertReport.CulpritsAre(stacks) : AlertReport.Inactive;
        }

        public override TaggedString GetExplanation()
        {
            CampaignManager manager = CampaignManager.Current;
            int count = stacks.Sum(t => t.stackCount);
            return "PMC_AlertUnanalyzedIntelDesc".Translate(count.Named("COUNT"), (manager?.Pool ?? 0).Named("POOL"), (manager?.CurrentCost ?? 0).Named("COST"),
                (manager?.StageLabel(manager.Stage) ?? "").Named("STAGE"));
        }
    }
}
