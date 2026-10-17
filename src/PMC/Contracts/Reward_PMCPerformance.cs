using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Grammar;

namespace PMC
{
    /// <summary>
    /// Shows a contract's Performance pool in the quest's reward list. Display only: the pay itself is
    /// QuestPart_PMCSplitPerformance, which is the same whichever reward the player picks.
    /// </summary>
    public class Reward_PMCPerformance : Reward
    {
        public int pool;
        public Faction faction;

        public override IEnumerable<GenUI.AnonymousStackElement> StackElements
        {
            get
            {
                if (faction == null)
                    yield break;
                yield return QuestPartUtility.GetStandardRewardStackElement(
                    faction.def.royalFavorLabel.CapitalizeFirst() + " " + pool + " " + "PMC_SplitSuffix".Translate(),
                    faction.def.RoyalFavorIcon, () => GetDescription(default).CapitalizeFirst() + ".");
            }
        }

        public override void InitFromValue(float rewardValue, RewardsGeneratorParams parms, out float valueActuallyUsed)
        {
            valueActuallyUsed = 0f;
        }

        public override IEnumerable<QuestPart> GenerateQuestParts(int index, RewardsGeneratorParams parms, string customLetterLabel, string customLetterText,
            RulePack customLetterLabelRules, RulePack customLetterTextRules)
        {
            yield break;
        }

        public override string GetDescription(RewardsGeneratorParams parms) =>
            "PMC_SplitPerformanceDesc".Translate(pool.Named("POOL"), (faction?.def.royalFavorLabel ?? "").Named("CURRENCY"));

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref pool, "pool");
            Scribe_References.Look(ref faction, "faction");
        }
    }
}
