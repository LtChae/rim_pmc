using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.Grammar;

namespace PMC
{
    /// <summary>
    /// Company contracts carry Intel on top of the chosen reward: more when they fight the campaign's target.
    /// Attached after generation, so it works for vanilla scripts in the contract pool as well as our own.
    /// </summary>
    public static class CampaignRewards
    {
        /// <summary>
        /// Adds the Intel reward to a freshly generated employer contract. Returns the amount (0 if none). Call it
        /// while the contract's ContractTarget scope is still open, or say whether it fights the campaign target:
        /// a contract's raid waves sit in delayed parts that Quest.InvolvedFactions doesn't list.
        /// </summary>
        public static int Attach(Quest quest, bool? againstTarget = null)
        {
            CampaignManager manager = CampaignManager.Current;
            Faction pmc = PMCFaction.Faction;
            if (quest == null || manager == null || !ServiceContract.Signed || !manager.DropsActive || pmc == null
                || !quest.InvolvedFactions.Contains(pmc) || quest.PartsListForReading.Any(p => p is QuestPart_PMCIntelReward))
            {
                return 0;
            }
            Faction target = manager.Target;
            bool against = againstTarget ?? (target != null && (ContractTarget.Target == target || quest.InvolvedFactions.Contains(target)));
            int amount = (against ? CampaignManager.Def.targetContractIntel : CampaignManager.Def.contractIntel).RandomInRange;
            if (amount <= 0)
                return 0;
            quest.AddPart(new QuestPart_PMCIntelReward { amount = amount });
            foreach (QuestPart_Choice choice in quest.PartsListForReading.OfType<QuestPart_Choice>())
            {
                foreach (QuestPart_Choice.Choice option in choice.choices)
                    option.rewards.Add(new Reward_PMCIntel { amount = amount });
            }
            return amount;
        }

        /// <summary>Delivers Intel by drop pod to the unit's main base. False if there is nowhere to send it.</summary>
        public static bool Deliver(int amount, Quest quest = null)
        {
            Map map = Redeployment.HomeMap();
            if (map == null || amount <= 0)
                return false;
            var things = new List<Thing>();
            int left = amount;
            while (left > 0)
            {
                Thing intel = ThingMaker.MakeThing(PMC_DefOf.PMC_Intel);
                intel.stackCount = System.Math.Min(left, PMC_DefOf.PMC_Intel.stackLimit);
                left -= intel.stackCount;
                things.Add(intel);
            }
            IntVec3 cell = DropCellFinder.TradeDropSpot(map);
            DropPodUtility.DropThingsNear(cell, map, things, forbid: false);
            Messages.Message("PMC_IntelDelivered".Translate(amount.Named("COUNT"), (quest?.name ?? "").Named("QUEST")),
                new LookTargets(cell, map), MessageTypeDefOf.PositiveEvent);
            return true;
        }
    }

    /// <summary>On the quest's success, HQ sends the Intel it promised.</summary>
    public class QuestPart_PMCIntelReward : QuestPart
    {
        public int amount;
        private bool delivered;

        public bool Delivered => delivered;

        public override void Cleanup()
        {
            base.Cleanup();
            if (delivered || quest.State != QuestState.EndedSuccess || !ServiceContract.Signed)
                return;
            delivered = true;
            CampaignRewards.Deliver(amount, quest);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref amount, "amount");
            Scribe_Values.Look(ref delivered, "delivered");
        }
    }

    /// <summary>Shows a contract's Intel in its reward list. Display only: QuestPart_PMCIntelReward delivers it.</summary>
    public class Reward_PMCIntel : Reward
    {
        public int amount;

        public override IEnumerable<GenUI.AnonymousStackElement> StackElements
        {
            get
            {
                ThingDef intel = PMC_DefOf.PMC_Intel;
                yield return QuestPartUtility.GetStandardRewardStackElement(intel.LabelCap + " x" + amount,
                    r => Widgets.ThingIcon(r, intel), () => GetDescription(default).CapitalizeFirst() + ".");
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

        public override string GetDescription(RewardsGeneratorParams parms) => "PMC_IntelRewardDesc".Translate(amount.Named("COUNT"));

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref amount, "amount");
        }
    }
}
