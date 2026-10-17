using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// Operation orders are plans bound to one company contract: their effect reaches members only on that
    /// contract's maps (its sites, waypoints, or the base it defends), and the plan ends with the contract.
    /// </summary>
    public static class OperationOrder
    {
        /// <summary>An accepted company contract with at least one place on the map to fight over.</summary>
        public static bool Eligible(Quest quest)
        {
            Faction pmc = PMCFaction.Faction;
            return quest != null && pmc != null && quest.State == QuestState.Ongoing && !quest.hidden
                && quest.InvolvedFactions.Contains(pmc) && ContractMaps(quest).Count > 0;
        }

        public static IEnumerable<Quest> EligibleQuests() =>
            Find.QuestManager.QuestsListForReading.Where(Eligible);

        /// <summary>
        /// The places this contract is about: the sites it spawns (ours and vanilla's), the maps it sends raids to,
        /// and the map its pay is tied to. Not its look targets in general: reward drop pods point at the home map.
        /// </summary>
        public static HashSet<MapParent> ContractMaps(Quest quest)
        {
            var maps = new HashSet<MapParent>();
            if (quest == null)
                return maps;
            foreach (QuestPart part in quest.PartsListForReading)
            {
                MapParent parent = null;
                if (part is QuestPart_SpawnWorldObject spawn)
                    parent = spawn.worldObject as MapParent;
                else if (part is QuestPart_Incident incident)
                    parent = incident.MapParent;
                else if (part is QuestPart_PMCSplitPerformance split)
                    parent = split.mapParent;
                if (parent != null)
                    maps.Add(parent);
            }
            return maps;
        }
    }
}
