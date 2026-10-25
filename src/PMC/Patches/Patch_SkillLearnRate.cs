using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Per-skill learning factors for Shooting and Melee, applied where vanilla applies AnimalsLearningFactor:
    /// to indirect XP only. High Drill raises them (PMC_Drilled stages).
    /// </summary>
    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.LearnRateFactor))]
    public static class Patch_SkillLearnRate
    {
        public static void Postfix(SkillRecord __instance, bool direct, ref float __result)
        {
            if (direct || DebugSettings.fastLearning || __instance.Pawn == null)
                return;
            if (__instance.def == SkillDefOf.Shooting)
                __result *= __instance.Pawn.GetStatValue(PMC_DefOf.PMC_ShootingLearningFactor);
            else if (__instance.def == SkillDefOf.Melee)
                __result *= __instance.Pawn.GetStatValue(PMC_DefOf.PMC_MeleeLearningFactor);
        }
    }
}
