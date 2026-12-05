using System;
using HarmonyLib;
using Verse;

namespace PMC
{
    /// <summary>A pawn that goes down rolls for Intel (IntelDrops), while it still lies on the map.</summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned")]
    public static class Patch_Pawn_HealthTracker_MakeDowned
    {
        public static void Postfix(Pawn ___pawn) => Patch_Pawn_Kill.SafeNotify(___pawn);
    }

    /// <summary>
    /// A pawn killed outright rolls for Intel (IntelDrops). A prefix, since Kill despawns the pawn before a postfix
    /// could see where it fell. A pawn downed first has already rolled.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill
    {
        public static void Prefix(Pawn __instance)
        {
            if (!__instance.Dead)
                SafeNotify(__instance);
        }

        /// <summary>A failure here must never stop a pawn from going down or dying.</summary>
        public static void SafeNotify(Pawn pawn)
        {
            try
            {
                IntelDrops.Notify_Fell(pawn);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[PMC] intel drop failed: " + e, 0x504D4349);
            }
        }
    }
}
