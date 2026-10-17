using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>Offers PMC contracts: vanilla quest scripts generated with the company's leader as the asker.</summary>
    public static class Contracts
    {
        public static ContractPoolDef Pool => PMC_DefOf.PMC_Contracts;

        /// <summary>
        /// The company's leader carries the top rank. Quest scripts pick askers either as faction leaders or as
        /// title holders in a seniority range; the rank makes the leader qualify for both.
        /// </summary>
        public static Pawn Asker()
        {
            Faction pmc = PMCFaction.Faction;
            Pawn leader = pmc?.leader;
            if (leader == null || leader.Dead || leader.royalty == null)
                return null;
            if (Membership.RankOf(leader) != PMC_DefOf.PMC_Colonel)
                MembershipActions.SetRank(leader, PMC_DefOf.PMC_Colonel);
            return leader;
        }

        /// <summary>Tries the pool in weighted random order and offers the first contract that can run.</summary>
        public static Quest TryOffer(bool sendLetter = true)
        {
            Map map = Find.AnyPlayerHomeMap;
            Pawn asker = Asker();
            if (map == null || asker == null)
            {
                PMCMod.Debug("no contract: no home map or no company leader");
                return null;
            }
            int members = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Count(Membership.IsMember);
            List<ContractEntry> candidates = Pool.contracts.Where(c => c.quest != null && members >= c.minMembers).ToList();
            float points = StorytellerUtility.DefaultThreatPointsNow(map);

            while (candidates.Count > 0)
            {
                ContractEntry entry = candidates.RandomElementByWeight(c => c.weight);
                candidates.Remove(entry);
                Slate slate = MakeSlate(asker, points);
                if (!entry.quest.CanRun(slate, map))
                    continue;
                Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(entry.quest, MakeSlate(asker, points));
                if (quest == null)
                    continue;
                if (!quest.InvolvedFactions.Contains(PMCFaction.Faction))
                {
                    // The script picked a different asker after all; withdraw it rather than mislabel it as a contract.
                    quest.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
                    PMCMod.Debug($"contract {entry.quest.defName} picked another asker; withdrawn");
                    continue;
                }
                if (sendLetter)
                    QuestUtility.SendLetterQuestAvailable(quest);
                PMCMod.Debug($"offered contract {entry.quest.defName} ({points:F0} points)");
                return quest;
            }
            PMCMod.Debug("no contract could run right now");
            return null;
        }

        /// <summary>Generates one specific contract now (debug actions, self-test). Null if it can't run.</summary>
        public static Quest Generate(QuestScriptDef script, bool sendLetter = false)
        {
            Map map = Find.AnyPlayerHomeMap;
            Pawn asker = Asker();
            if (map == null || asker == null)
                return null;
            float points = StorytellerUtility.DefaultThreatPointsNow(map);
            if (!script.CanRun(MakeSlate(asker, points), map))
                return null;
            Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(script, MakeSlate(asker, points));
            if (quest != null && sendLetter)
                QuestUtility.SendLetterQuestAvailable(quest);
            return quest;
        }

        private static Slate MakeSlate(Pawn asker, float points)
        {
            var slate = new Slate();
            slate.Set("points", points);
            slate.Set("asker", asker);
            slate.Set("askerIsNullChance", 0f);
            return slate;
        }
    }
}
