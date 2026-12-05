using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>Quest generation pieces shared by our contract roots.</summary>
    public static class ContractGen
    {
        /// <summary>
        /// The contract's enemy: the faction HQ aimed this contract at, if any (ContractTarget: a campaign target or a rival company),
        /// otherwise any hostile humanlike faction that can field a combat group, rival companies included.
        /// </summary>
        public static bool TryFindEnemy(out Faction enemy)
        {
            enemy = ContractTarget.Target;
            if (enemy != null)
                return true;
            return Find.FactionManager.AllFactionsListForReading
                .Where(f => !f.IsPlayer && !f.defeated && !f.Hidden && !f.temporary && !PMCFaction.IsEmployer(f)
                    && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer)
                    && f.def.pawnGroupMakers != null && f.def.pawnGroupMakers.Any(m => m.kindDef == PawnGroupKindDefOf.Combat))
                .TryRandomElement(out enemy);
        }

        /// <summary>The contract's Performance pool, from the slate's reward value.</summary>
        public static int PerformancePool(ContractTuning tuning)
        {
            float rewardValue = QuestGen.slate.Get("rewardValue", 0f);
            float favor = RewardsGenerator.RewardValueToRoyalFavorCurve.Evaluate(rewardValue) * tuning.performancePoolFactor;
            return Mathf.Clamp(GenMath.RoundRandom(favor), tuning.performancePool.min, tuning.performancePool.max);
        }

        /// <summary>
        /// On success: the vanilla reward choice (items or goodwill, never favor to a single accepter), plus the
        /// Performance pool split among the members who took part (see QuestPart_PMCSplitPerformance). The pool is
        /// listed in every choice.
        /// </summary>
        public static QuestPart_PMCSplitPerformance AddPayout(Quest quest, MapParent payMap, string successSignal, int pool,
            List<string> recordSignals = null, bool payLentPawns = false)
        {
            Slate slate = QuestGen.slate;
            Faction pmc = PMCFaction.Faction;
            Pawn asker = slate.Get<Pawn>("asker");
            var parms = new RewardsGeneratorParams
            {
                giverFaction = pmc,
                allowGoodwill = true,
                allowRoyalFavor = false,
                thingRewardItemsOnly = true
            };
            QuestPart_Choice choice = quest.GiveRewards(parms, successSignal, asker: asker);
            if (choice == null)
            {
                choice = quest.RewardChoice();
                choice.inSignalChoiceUsed = successSignal;
            }
            if (choice.choices.Count == 0)
                choice.choices.Add(new QuestPart_Choice.Choice());
            foreach (QuestPart_Choice.Choice option in choice.choices)
                option.rewards.Add(new Reward_PMCPerformance { pool = pool, faction = pmc });

            var split = new QuestPart_PMCSplitPerformance { inSignal = successSignal, mapParent = payMap, pool = pool, payLentPawns = payLentPawns };
            if (recordSignals != null)
                split.recordSignals.AddRange(recordSignals);
            quest.AddPart(split);
            slate.Set("performance", pool);
            slate.Set("performanceLabel", pmc.def.royalFavorLabel);
            return split;
        }

        /// <summary>Debug and self-test override for <see cref="RollBadIntel"/>: true or false forces the outcome, null rolls.</summary>
        public static bool? ForceBadIntel;

        /// <summary>The chance of bad intel, lowered by an Intelligence estimate.</summary>
        public static float BadIntelChance(ContractTuning tuning) => tuning.badIntelChance * PlanManager.BadIntelChanceFactor();

        /// <summary>Whether HQ's intel on this contract is wrong, and by how much the real enemy outweighs the briefing.</summary>
        public static bool RollBadIntel(ContractTuning tuning, out float factor)
        {
            factor = 1f;
            if (!(ForceBadIntel ?? Rand.Chance(BadIntelChance(tuning))))
                return false;
            factor = tuning.badIntelFactor.RandomInRange;
            return true;
        }

        /// <summary>
        /// A letter, sent when the enemy shows up, that tells the player the briefing was wrong. With no
        /// <paramref name="inSignal"/> it fires on the slate's current inSignal (inside a Delay's inner action).
        /// </summary>
        public static QuestPart_Letter AddBadIntelLetter(Quest quest, string textKey, string inSignal = null, IEnumerable<object> lookTargets = null)
        {
            return quest.Letter(LetterDefOf.ThreatBig, inSignal, lookTargets: lookTargets,
                label: "PMC_BadIntelLabel".Translate(), text: textKey.Translate());
        }

        /// <summary>A failure signal costs standing and ends the quest as failed.</summary>
        public static void FailOn(Quest quest, string signal, ContractTuning tuning)
        {
            quest.AddPart(new QuestPart_PMCStandingPenalty { inSignal = signal, amount = tuning.failPenalty, reasonKey = "PMC_StandingReason_ContractFailed" });
            quest.End(QuestEndOutcome.Fail, inSignal: signal, sendStandardLetter: true);
        }
    }
}
