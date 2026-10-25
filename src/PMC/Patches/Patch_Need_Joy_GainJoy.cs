using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// A Morale plan makes members get more out of recreation. There is no pawn stat for joy gain (JoyGainFactor
    /// belongs to the joy source), so the amount is scaled at the single gain point. The plan hediff is checked
    /// first, so everyone else pays for one hediff lookup.
    /// </summary>
    [HarmonyPatch(typeof(Need_Joy), nameof(Need_Joy.GainJoy))]
    public static class Patch_Need_Joy_GainJoy
    {
        public static void Prefix(ref float amount, Pawn ___pawn)
        {
            if (amount <= 0f || ___pawn?.health == null || !___pawn.health.hediffSet.HasHediff(PMC_DefOf.PMC_Morale.hediff))
                return;
            amount *= PlanManager.JoyGainFactor(___pawn);
        }
    }
}
