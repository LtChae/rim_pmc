using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Finds the companies in the current game. A planet may hold several PMCs (one FactionDef, several instances);
    /// the colony serves at most one of them, the employer. The rest are its rivals.
    /// </summary>
    public static class PMCFaction
    {
        private static readonly List<Faction> tmpAll = new List<Faction>();

        /// <summary>
        /// The company the colony serves: the employer while signed. Before signing it's the first company on the
        /// planet, a stand-in for the systems that only need "a company" (status rules, unsigned checks).
        /// Null if the current game has none.
        /// </summary>
        public static Faction Faction
        {
            get
            {
                if (Current.Game == null || Find.FactionManager == null)
                    return null;
                Faction employer = ServiceContract.Current?.Employer;
                if (employer != null && !employer.defeated)
                    return employer;
                List<Faction> factions = Find.FactionManager.AllFactionsListForReading;
                for (int i = 0; i < factions.Count; i++)
                {
                    if (IsPMC(factions[i]) && !factions[i].defeated)
                        return factions[i];
                }
                return null;
            }
        }

        /// <summary>Every company on the planet that isn't defeated. A shared list: copy it before keeping it.</summary>
        public static List<Faction> All
        {
            get
            {
                tmpAll.Clear();
                if (Current.Game == null || Find.FactionManager == null)
                    return tmpAll;
                foreach (Faction faction in Find.FactionManager.AllFactionsListForReading)
                {
                    if (IsPMC(faction) && !faction.defeated)
                        tmpAll.Add(faction);
                }
                return tmpAll;
            }
        }

        /// <summary>Any company, employer or rival. Right for the rank ladder, which every company shares.</summary>
        public static bool IsPMC(Faction faction) => faction != null && faction.def == PMC_DefOf.PMC_Company;

        /// <summary>The company the colony has signed with.</summary>
        public static bool IsEmployer(Faction faction) => faction != null && ServiceContract.Signed && faction == ServiceContract.Current.Employer;

        /// <summary>Another company while the colony is under contract. Rivals stay the colony's enemies.</summary>
        public static bool IsRival(Faction faction) => IsPMC(faction) && ServiceContract.Signed && faction != ServiceContract.Current.Employer;
    }
}
