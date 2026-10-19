using HarmonyLib;
using RimWorld;

namespace PMC
{
    /// <summary>
    /// Goodwill between the employer and the player is the unit's standing. It may fall, but never below the floor:
    /// vanilla breaks an alliance at 0 (FactionRelation.CheckKindThresholds), and the company must stay an ally.
    /// Vanilla scales a hit up when goodwill sits above its natural level (CalculateAdjustedGoodwillChange), so the
    /// change is shrunk until the adjusted result lands on or above the floor. Before the colony signs, and for
    /// every other company, the floor doesn't apply.
    /// </summary>
    [HarmonyPatch(typeof(Faction), nameof(Faction.TryAffectGoodwillWith))]
    public static class Patch_Faction_TryAffectGoodwillWith
    {
        public static void Prefix(Faction __instance, Faction other, ref int goodwillChange)
        {
            if (goodwillChange >= 0 || other == null)
                return;
            bool employerAndPlayer = (PMCFaction.IsEmployer(__instance) && other.IsPlayer)
                || (__instance.IsPlayer && PMCFaction.IsEmployer(other));
            if (!employerAndPlayer)
                return;
            int floor = PMC_DefOf.PMC_Command?.standingFloor ?? 1;
            int current = __instance.BaseGoodwillWith(other);
            while (goodwillChange < 0 && current + __instance.CalculateAdjustedGoodwillChange(other, goodwillChange) < floor)
                goodwillChange++;
        }
    }
}
