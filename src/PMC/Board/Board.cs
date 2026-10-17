using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.AI.Group;

namespace PMC
{
    /// <summary>
    /// HQ's promotion board: the way an officer gets promoted when nobody in the unit outranks the new rank.
    /// The player requests it at the unit colors; a senior officer visits and the board sits at the colors.
    /// </summary>
    public static class Board
    {
        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        /// <summary>Officers whose next promotion no local officer can preside over.</summary>
        public static List<Pawn> OfficersNeedingBoard()
        {
            var list = new List<Pawn>();
            // Snapshot: PawnsFinder refills one shared list on every access, and the checks below read it again.
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.ToList())
            {
                if (Membership.IsOfficer(pawn) && Membership.CountsTowardCapacity(pawn) && MembershipActions.CanBePromoted(pawn)
                    && !MembershipActions.AnyLocalPresiderFor(pawn))
                    list.Add(pawn);
            }
            return list;
        }

        public static Quest ActiveQuest()
        {
            List<Quest> quests = Find.QuestManager.QuestsListForReading;
            for (int i = 0; i < quests.Count; i++)
            {
                if (quests[i].root == PMC_DefOf.PMC_PromotionBoard && !quests[i].Historical)
                    return quests[i];
            }
            return null;
        }

        public static AcceptanceReport CanRequest()
        {
            if (PMCFaction.Faction == null)
                return "PMC_CannotEnlist_NoCompany".Translate();
            if (ActiveQuest() != null)
                return "PMC_BoardAlreadyRequested".Translate();
            int ticksLeft = CommandState.Current?.BoardCooldownTicksLeft ?? 0;
            if (ticksLeft > 0)
                return "PMC_BoardCooldown".Translate(ticksLeft.ToStringTicksToPeriod().Named("LEFT"));
            if (OfficersNeedingBoard().Count == 0)
                return "PMC_BoardNobodyNeeds".Translate();
            return true;
        }

        public static Quest Request(Map map, bool sendLetter = true)
        {
            if (!CanRequest().Accepted || map == null)
                return null;
            var slate = new Slate();
            slate.Set("map", map);
            slate.Set("points", StorytellerUtility.DefaultThreatPointsNow(map));
            if (!PMC_DefOf.PMC_PromotionBoard.CanRun(slate, map))
                return null;
            Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(PMC_DefOf.PMC_PromotionBoard, slate);
            if (sendLetter)
                QuestUtility.SendLetterQuestAvailable(quest);
            CommandState.Current?.Notify_BoardRequested();
            PMCMod.Debug("promotion board requested");
            return quest;
        }

        /// <summary>The board visitor's lord job on this map, if the visitor is there and waiting.</summary>
        public static LordJob_PMCBoardVisit WaitingVisit(Map map)
        {
            if (map == null)
                return null;
            List<Lord> lords = map.lordManager.lords;
            for (int i = 0; i < lords.Count; i++)
            {
                if (lords[i].LordJob is LordJob_PMCBoardVisit visit && visit.Waiting)
                    return visit;
            }
            return null;
        }

        /// <summary>Whether the visiting board can promote this officer: the visitor holds the target rank or higher.</summary>
        public static bool CanPromote(LordJob_PMCBoardVisit visit, Pawn candidate)
        {
            RoyalTitleDef target = MembershipActions.NextPromotion(candidate);
            RoyalTitleDef visitorRank = Membership.RankOf(visit?.visitor);
            return target != null && visitorRank != null && Membership.IsOfficer(candidate) && MembershipActions.CanBePromoted(candidate)
                && visitorRank.seniority >= target.seniority;
        }
    }
}
