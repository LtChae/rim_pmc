using HarmonyLib;
using RimWorld;

namespace PMC
{
    /// <summary>
    /// Goodwill between the company and the player is the unit's standing. It may fall, but never below the floor:
    /// vanilla breaks an alliance at 0 (FactionRelation.CheckKindThresholds), and the company must stay an ally.
    /// Negative changes are not scaled by vanilla here (natural goodwill is pinned at 100), so clamping the raw change is exact.
    /// </summary>
    [HarmonyPatch(typeof(Faction), nameof(Faction.TryAffectGoodwillWith))]
    public static class Patch_Faction_TryAffectGoodwillWith
    {
        public static void Prefix(Faction __instance, Faction other, ref int goodwillChange)
        {
            if (goodwillChange >= 0 || other == null)
                return;
            bool pmcAndPlayer = (PMCFaction.IsPMC(__instance) && other.IsPlayer)
                || (__instance.IsPlayer && PMCFaction.IsPMC(other));
            if (!pmcAndPlayer)
                return;
            int floor = PMC_DefOf.PMC_Command?.standingFloor ?? 1;
            int room = __instance.BaseGoodwillWith(other) - floor;
            if (goodwillChange < -room)
                goodwillChange = room > 0 ? -room : 0;
        }
    }
}
