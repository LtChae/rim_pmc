using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// After any PMC rank change: enlisted ranks never make a pawn conceited (officer ranks follow vanilla),
    /// and the pawn's policies follow the new status.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_RoyaltyTracker), "OnPostTitleChanged")]
    public static class Patch_Pawn_RoyaltyTracker_OnPostTitleChanged
    {
        public static void Postfix(Pawn_RoyaltyTracker __instance, Faction faction, RoyalTitleDef newTitle)
        {
            if (!PMCFaction.IsPMC(faction))
                return;
            Pawn pawn = __instance.pawn;
            RoyalTitle title = __instance.GetCurrentTitleInFaction(faction);
            if (title != null)
                title.conceited = Membership.IsOfficerRank(newTitle) && RoyalTitleUtility.ShouldBecomeConceitedOnNewTitle(pawn);
            PMCGameComponent.Instance?.RefreshPolicies(pawn);
        }
    }
}
