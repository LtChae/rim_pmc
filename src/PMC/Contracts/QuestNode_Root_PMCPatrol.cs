using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Patrol: sweep a chain of waypoints near the base (within ContractTuning.maxFromBase) within a time limit. Each waypoint may hold a threat (vanilla quest-threat
    /// site parts: ambushes, manhunters, outposts, mechanoids) or nothing; at least one does. A waypoint counts as
    /// swept once nothing hostile is left on its map (SitePartWorker_PMCPatrolWaypoint). An empty one is a PatrolCheckpoint, swept on the world map as soon
    /// as a caravan reaches it, with no map generated.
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
                if (!TileFinder.TryFindNewSiteTile(out PlanetTile tile, previous, tuning.waypointSpacing.min, tuning.waypointSpacing.max,
                        validator: t => Find.WorldGrid.ApproxDistanceInTiles(map.Tile, t) <= tuning.maxFromBase))
                    break;
                string name = "waypoint" + i;
                bool threat = i == forcedThreat || Rand.Chance(tuning.threatChance);
                WorldObject waypoint;
                string sweptSignal;
                if (threat && SiteMakerHelper.TryFindSiteParams_SingleSitePart(tuning.threatTag, out SitePartDef threatPart, out Faction owner))
                {
                    var parts = new List<SitePartDef> { PMC_DefOf.PMC_PatrolWaypoint, threatPart };
                    bool worse = badIntel && i == forcedThreat;
                    SiteMakerHelper.GenerateDefaultParams(worse ? points * factor : points, tile, owner, parts, out List<SitePartDefWithParams> withParams);
                    Site site = QuestGen_Sites.GenerateSite(withParams, tile, owner);
                    if (worse)
                        ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelPatrol", name + ".MapGenerated", new object[] { site });
                    waypoint = site;
                    sweptSignal = name + "." + SitePartWorker_PMCPatrolWaypoint.SweptSignal;
                }
                else
                {
                    // Nothing here: a world object that resolves when a caravan reaches it, without building a map.
                    waypoint = WorldObjectMaker.MakeWorldObject(PMC_DefOf.PMC_PatrolCheckpoint);
                    waypoint.Tile = tile;
                    sweptSignal = name + "." + PatrolCheckpoint.SweptSignal;
                }
                slate.Set(name, waypoint);
                quest.SpawnWorldObject(waypoint);
                // All waypoints vanish together when the time runs out.
                quest.WorldObjectTimeout(waypoint, patrolTicks);
                swept.Add(QuestGenUtility.HardcodedSignalWithQuestID(sweptSignal));
                previous = tile;
            }

            // The contract fails on its own timer, not a waypoint's: a timeout on a world object that is already gone never fires.
            quest.Delay(patrolTicks, null, outSignalComplete: late, isQuestTimeout: true);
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
