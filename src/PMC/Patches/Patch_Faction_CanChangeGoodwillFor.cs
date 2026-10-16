using HarmonyLib;
using RimWorld;

namespace PMC
{
    /// <summary>The company is permanently allied with the player: goodwill between them never drops.</summary>
    [HarmonyPatch(typeof(Faction), nameof(Faction.CanChangeGoodwillFor))]
    public static class Patch_Faction_CanChangeGoodwillFor
    {
        public static bool Prefix(Faction __instance, Faction other, int goodwillChange, ref bool __result)
        {
            if (goodwillChange >= 0 || other == null)
                return true;
            bool pmcAndPlayer = (PMCFaction.IsPMC(__instance) && other.IsPlayer)
                || (__instance.IsPlayer && PMCFaction.IsPMC(other));
            if (!pmcAndPlayer)
                return true;
            __result = false;
            return false;
        }
    }
}
