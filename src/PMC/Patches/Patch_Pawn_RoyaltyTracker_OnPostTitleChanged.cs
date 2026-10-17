using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// After any PMC rank change: enlisted ranks never make a pawn conceited (officer ranks follow vanilla),
    /// the pawn's policies follow the new status, and losing the rank drops the company's permits.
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
            // Vanilla keeps permits when a title is removed outright; a follower must not call company support.
            if (newTitle == null)
                __instance.AllFactionPermits.RemoveAll(p => p.Faction == faction);
            PMCGameComponent.Instance?.RefreshPolicies(pawn);
        }
    }
}
