using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// PMC ranks change only through our code (enlistment, promotion rituals, commissions).
    /// Blocks vanilla's own update paths, e.g. GainFavor with a negative amount, which would otherwise
    /// auto-promote several ranks at once and turn followers into privates.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.TryUpdateTitle))]
    public static class Patch_Pawn_RoyaltyTracker_TryUpdateTitle
    {
        public static bool Prefix(Faction faction, ref bool __result)
        {
            if (!PMCFaction.IsPMC(faction) || MembershipActions.ChangingTitle)
                return true;
            __result = false;
            return false;
        }
    }

    /// <summary>For the PMC, "can update" means "eligible for promotion": member, below the gate, enough Performance.</summary>
    [HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.CanUpdateTitle))]
    public static class Patch_Pawn_RoyaltyTracker_CanUpdateTitle
    {
        public static void Postfix(Pawn_RoyaltyTracker __instance, Faction faction, ref bool __result)
        {
            if (PMCFaction.IsPMC(faction))
                __result = MembershipActions.CanBePromoted(__instance.pawn);
        }
    }

    /// <summary>
    /// Caps the "title reachable with this much Performance" at the top enlisted rank for enlisted pawns,
    /// and returns nothing for followers (Performance alone never enlists anyone).
    /// </summary>
    [HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.GetTitleAwardedWhenUpdating))]
    public static class Patch_Pawn_RoyaltyTracker_GetTitleAwardedWhenUpdating
    {
        public static void Postfix(Pawn_RoyaltyTracker __instance, Faction faction, ref RoyalTitleDef __result)
        {
            if (!PMCFaction.IsPMC(faction) || __result == null)
                return;
            RoyalTitleDef current = __instance.GetCurrentTitle(faction);
            if (current == null)
            {
                __result = null;
                return;
            }
            if (Membership.IsEnlistedRank(current) && Membership.IsOfficerRank(__result))
            {
                RoyalTitleDef cap = PMC_DefOf.PMC_SergeantMajor;
                __result = current.seniority >= cap.seniority ? null : cap;
            }
        }
    }

    /// <summary>Keeps the PMC out of the "any faction" check that drives vanilla ceremony quests and throne assignment.</summary>
    [HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.CanUpdateTitleOfAnyFaction))]
    public static class Patch_Pawn_RoyaltyTracker_CanUpdateTitleOfAnyFaction
    {
        public static bool Prefix(Pawn_RoyaltyTracker __instance, out Faction faction, ref bool __result)
        {
            foreach (Faction other in Find.FactionManager.AllFactions)
            {
                if (PMCFaction.IsPMC(other))
                    continue;
                if (__instance.CanUpdateTitle(other))
                {
                    faction = other;
                    __result = true;
                    return false;
                }
            }
            faction = null;
            __result = false;
            return false;
        }
    }

    /// <summary>No vanilla bestowing ceremony for the PMC; promotions use the company's own ritual.</summary>
    [HarmonyPatch(typeof(RoyalTitleUtility), nameof(RoyalTitleUtility.ShouldGetBestowingCeremonyQuest), new[] { typeof(Pawn), typeof(Faction) })]
    public static class Patch_RoyalTitleUtility_ShouldGetBestowingCeremonyQuest
    {
        public static void Postfix(Faction faction, ref bool __result)
        {
            if (PMCFaction.IsPMC(faction))
                __result = false;
        }
    }

    [HarmonyPatch(typeof(RoyalTitleUtility), nameof(RoyalTitleUtility.ShouldGetBestowingCeremonyQuest), new[] { typeof(Pawn), typeof(Faction) }, new[] { ArgumentType.Normal, ArgumentType.Out })]
    public static class Patch_RoyalTitleUtility_ShouldGetBestowingCeremonyQuest_Any
    {
        public static void Postfix(ref Faction faction, ref bool __result)
        {
            if (__result && PMCFaction.IsPMC(faction))
            {
                __result = false;
                faction = null;
            }
        }
    }

    /// <summary>PMC ranks are never inherited, so no heir is chosen (vanilla would scan every world pawn).</summary>
    [HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.AssignHeirIfNone))]
    public static class Patch_Pawn_RoyaltyTracker_AssignHeirIfNone
    {
        public static bool Prefix(Faction faction) => !PMCFaction.IsPMC(faction);
    }

    /// <summary>OnFavorChanged generates a ceremony quest directly, bypassing the checks above.</summary>
    [HarmonyPatch(typeof(RoyalTitleUtility), nameof(RoyalTitleUtility.GenerateBestowingCeremonyQuest))]
    public static class Patch_RoyalTitleUtility_GenerateBestowingCeremonyQuest
    {
        public static bool Prefix(Faction faction) => !PMCFaction.IsPMC(faction);
    }
}
