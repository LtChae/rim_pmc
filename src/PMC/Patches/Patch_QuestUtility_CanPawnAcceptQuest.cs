using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Only unit members can accept a quest that pays PMC Performance to its accepter.</summary>
    [HarmonyPatch(typeof(QuestUtility), nameof(QuestUtility.CanPawnAcceptQuest))]
    public static class Patch_QuestUtility_CanPawnAcceptQuest
    {
        public static void Postfix(Pawn p, Quest quest, ref bool __result)
        {
            if (!__result || quest == null || Membership.IsMember(p))
                return;
            if (PaysPerformanceToAccepter(quest))
                __result = false;
        }

        public static bool PaysPerformanceToAccepter(Quest quest)
        {
            foreach (QuestPart part in quest.PartsListForReading)
            {
                if (part is QuestPart_GiveRoyalFavor favor && favor.giveToAccepter && PMCFaction.IsPMC(favor.faction))
                    return true;
                if (part is QuestPart_Choice choice)
                {
                    foreach (QuestPart_Choice.Choice option in choice.choices)
                    {
                        foreach (Reward reward in option.rewards)
                        {
                            if (reward is Reward_RoyalFavor royalFavor && PMCFaction.IsPMC(royalFavor.faction))
                                return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
