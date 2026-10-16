using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Finds the company faction in the current game.</summary>
    public static class PMCFaction
    {
        private static Faction cached;
        private static Game cachedFor;

        /// <summary>The PMC faction, or null if the current game has none.</summary>
        public static Faction Faction
        {
            get
            {
                Game game = Current.Game;
                if (game == null)
                    return null;
                if (cachedFor != game || cached == null)
                {
                    cached = Find.FactionManager?.FirstFactionOfDef(PMC_DefOf.PMC_Company);
                    cachedFor = cached != null ? game : null;
                }
                return cached;
            }
        }

        public static bool IsPMC(Faction faction) => faction != null && faction.def == PMC_DefOf.PMC_Company;

        public static void ClearCache()
        {
            cached = null;
            cachedFor = null;
        }
    }
}
