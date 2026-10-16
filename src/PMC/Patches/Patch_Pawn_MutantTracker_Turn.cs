using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>A member turned into a ghoul or other mutant gets an honorable discharge.</summary>
    [HarmonyPatch(typeof(Pawn_MutantTracker), nameof(Pawn_MutantTracker.Turn))]
    public static class Patch_Pawn_MutantTracker_Turn
    {
        public static void Postfix(Pawn ___pawn)
        {
            StatusRules.Enforce(___pawn);
        }
    }
}
