using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Patrol: sweep a chain of waypoints within a time limit. Each waypoint may hold a threat (vanilla quest-threat
    /// site parts: ambushes, manhunters, outposts, mechanoids) or nothing; at least one does. A waypoint counts as
    /// swept once nothing hostile is left on its map, which for an empty one is as soon as the unit arrives.
    /// Members present at any sweep share the pay. Running out of time fails the contract.
    /// Slate in: asker, points; map (optional).
    /// </summary>
    public class QuestNode_Root_PMCPatrol : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && PMC_DefOf.PMC_PatrolWaypoint != null && map != null
                && TileFinder.TryFindNewSiteTile(out _, map.Tile, tuning.waypointSpacing.min, tuning.waypointSpacing.max)
                && SiteMakerHelper.TryFindSiteParams_SingleSitePart(tuning.threatTag, out _, out _);
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);

            Map map = slate.Get<Map>("map") ?? QuestGen_Get.GetMap();
            slate.Set("map", map);
            float points = slate.Get("points", 0f) * tuning.pointsFactor.RandomInRange;
            slate.Set("points", points);
            QuestScriptDefOf.Util_GetDefaultRewardValueFromPoints.Run();

            int count = tuning.waypoints.RandomInRange;
            int forcedThreat = Rand.Range(0, count);
            // Bad intel: the guaranteed threat is heavier than briefed, and the letter comes when the patrol gets there.
            bool badIntel = ContractGen.RollBadIntel(tuning, out float factor);
            int patrolTicks = (int)(tuning.patrolDays * GenDate.TicksPerDay);
            string late = QuestGenUtility.HardcodedSignalWithQuestID("patrolTimeout");
            var swept = new List<string>();
            PlanetTile previous = map.Tile;
            for (int i = 0; i < count; i++)
            {
                if (!TileFinder.TryFindNewSiteTile(out PlanetTile tile, previous, tuning.waypointSpacing.min, tuning.waypointSpacing.max))
                    break;
                var parts = new List<SitePartDef> { PMC_DefOf.PMC_PatrolWaypoint };
                Faction owner = null;
                bool threat = i == forcedThreat || Rand.Chance(tuning.threatChance);
                if (threat && SiteMakerHelper.TryFindSiteParams_SingleSitePart(tuning.threatTag, out SitePartDef threatPart, out owner))
                    parts.Add(threatPart);
                bool worse = badIntel && i == forcedThreat && parts.Count > 1;
                SiteMakerHelper.GenerateDefaultParams(worse ? points * factor : points, tile, owner, parts, out List<SitePartDefWithParams> withParams);
                Site site = QuestGen_Sites.GenerateSite(withParams, tile, owner);
                string name = "waypoint" + i;
                if (worse)
                    ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelPatrol", name + ".MapGenerated", new object[] { site });
                slate.Set(name, site);
                quest.SpawnWorldObject(site);
                // All waypoints vanish together when the time runs out; the first one also fails the contract.
                quest.WorldObjectTimeout(site, patrolTicks, outSignalsCompleted: i == 0 ? new List<string> { late } : null, isQuestTimeout: i == 0);
                swept.Add(QuestGenUtility.HardcodedSignalWithQuestID(name + ".AllEnemiesDefeated"));
                previous = tile;
            }

            string done = QuestGenUtility.HardcodedSignalWithQuestID("patrolDone");
            quest.SignalPassAll(null, swept, done);
            ContractGen.AddPayout(quest, null, done, ContractGen.PerformancePool(tuning), recordSignals: swept);
            quest.End(QuestEndOutcome.Success, inSignal: done, sendStandardLetter: true);
            ContractGen.FailOn(quest, late, tuning);

            slate.Set("waypointCount", swept.Count);
            slate.Set("patrolDays", tuning.patrolDays.ToString("0.#"));
        }
    }
}
