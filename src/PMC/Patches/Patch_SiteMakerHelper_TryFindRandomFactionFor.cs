using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;

namespace PMC
{
    /// <summary>
    /// Points the sites of a rival-targeted contract at the rival company: vanilla camp and stash scripts and our
    /// Patrol's threat waypoints all pick their owner here. Only while HQ generates a contract aimed at a rival
    /// (ContractTarget), only when vanilla picked some faction (faction-less threats like manhunters stay as they
    /// are), and only when the rival may own those parts.
    /// </summary>
    [HarmonyPatch(typeof(SiteMakerHelper), nameof(SiteMakerHelper.TryFindRandomFactionFor))]
    public static class Patch_SiteMakerHelper_TryFindRandomFactionFor
    {
        public static void Postfix(IEnumerable<SitePartDef> parts, ref Faction faction, bool disallowNonHostileFactions,
            Predicate<Faction> extraFactionValidator, ref bool __result)
        {
            Faction rival = ContractTarget.Target;
            if (rival == null || !__result || faction == null || faction == rival)
                return;
            if (SiteMakerHelper.FactionCanOwn(parts, rival, disallowNonHostileFactions, extraFactionValidator))
                faction = rival;
        }
    }
}
