using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Company quests offer troops as a reward only while the unit has a free command slot.</summary>
    [HarmonyPatch(typeof(RewardsGenerator), "GenerateThingReward")]
    public static class Patch_RewardsGenerator_GenerateThingReward
    {
        public static void Prefix(ref RewardsGeneratorParams parms)
        {
            if (PMCFaction.IsEmployer(parms.giverFaction) && !Capacity.HasFreeSlot())
                parms.thingRewardItemsOnly = true;
        }
    }

    /// <summary>
    /// A troop reward from a company quest is a PMC route, so the pawn arrives already enlisted as a private.
    /// Runs when the chosen reward's quest parts are made, not for every candidate reward that gets thrown away.
    /// </summary>
    [HarmonyPatch(typeof(Reward_Pawn), nameof(Reward_Pawn.GenerateQuestParts))]
    public static class Patch_Reward_Pawn_GenerateQuestParts
    {
        public static void Prefix(Reward_Pawn __instance, RewardsGeneratorParams parms)
        {
            Pawn pawn = __instance.pawn;
            if (!PMCFaction.IsEmployer(parms.giverFaction) || pawn?.royalty == null || !Capacity.HasFreeSlot())
                return;
            if (!pawn.DevelopmentalStage.Adult() || pawn.WorkTagIsDisabled(WorkTags.Violent))
                return;
            Dispatch.Prepare(pawn, PMC_DefOf.PMC_Private);
        }
    }
}
