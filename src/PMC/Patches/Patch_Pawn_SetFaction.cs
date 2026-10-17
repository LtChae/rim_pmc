using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Only PMC routes keep status: a ranked pawn joining the player keeps the rank only if HQ dispatched them.</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction))]
    public static class Patch_Pawn_SetFaction
    {
        public static void Prefix(Pawn __instance, out bool __state)
        {
            __state = __instance.Faction != null && __instance.Faction.IsPlayer;
        }

        public static void Postfix(Pawn __instance, Faction newFaction, bool __state)
        {
            if (__state || newFaction == null || !newFaction.IsPlayer || !__instance.RaceProps.Humanlike)
                return;
            Dispatch.OnJoinedPlayer(__instance);
        }
    }
}
