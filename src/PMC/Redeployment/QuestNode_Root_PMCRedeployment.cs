using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Redeployment: HQ orders the unit to a new area by a deadline. How it gets there is the player's business:
    /// after accepting, a letter offers company shuttles, or the unit makes its own way (gravship, caravan, pods,
    /// anything a mod adds). The order is met once enough members are on a player home within the area.
    /// Followers come along or stay behind as the player sees fit; the old base is not HQ's concern.
    /// Slate in: asker; map (optional).
    /// </summary>
    public class QuestNode_Root_PMCRedeployment : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Redeployment.HomeMap();
            return PMCFaction.Faction != null && ModsConfig.RoyaltyActive && map != null
                && PMC_DefOf.PMC_AssemblyArea != null && TryFindArea(map.Tile, tuning, out _);
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);

            Map map = slate.Get<Map>("map") ?? Redeployment.HomeMap();
            slate.Set("map", map);
            slate.Set("rewardValue", tuning.rewardValue.RandomInRange);
            TryFindArea(map.Tile, tuning, out PlanetTile tile);

            var area = (WorldObject_PMCAssemblyArea)WorldObjectMaker.MakeWorldObject(PMC_DefOf.PMC_AssemblyArea);
            area.Tile = tile;
            area.radius = tuning.areaRadius;
            slate.Set("area", area);
            quest.SpawnWorldObject(area);

            string accepted = slate.Get<string>("inSignal");
            string arrived = QuestGenUtility.HardcodedSignalWithQuestID("unitArrived");
            string late = QuestGenUtility.HardcodedSignalWithQuestID("deadlinePassed");
            string shuttlesRequested = QuestGenUtility.HardcodedSignalWithQuestID("shuttlesRequested");
            int deadlineTicks = (int)(tuning.deadlineDays.RandomInRange * GenDate.TicksPerDay);

            quest.AddPart(new QuestPart_PMCRedeployChoice { inSignal = accepted, shuttlesSignal = shuttlesRequested });
            quest.AddPart(new QuestPart_PMCRedeployShuttles
            {
                inSignal = shuttlesRequested,
                mapParent = map.Parent,
                area = area,
                waitTicks = (int)(tuning.shuttleWaitDays * GenDate.TicksPerDay),
                pawnsPerShuttle = tuning.pawnsPerShuttle,
                maxShuttles = tuning.maxShuttles
            });
            var arrival = new QuestPart_PMCRedeployArrival
            {
                inSignalEnable = accepted,
                area = area,
                memberFraction = tuning.memberFraction
            };
            arrival.outSignalsCompleted.Add(arrived);
            quest.AddPart(arrival);
            quest.Delay(deadlineTicks, null, outSignalComplete: late, isQuestTimeout: true);

            // The arrival signal names the new base, so the members on it are recorded and paid in one go.
            ContractGen.AddPayout(quest, null, arrived, ContractGen.PerformancePool(tuning), recordSignals: new System.Collections.Generic.List<string> { arrived });
            quest.End(QuestEndOutcome.Success, inSignal: arrived, sendStandardLetter: true);
            ContractGen.FailOn(quest, late, tuning);

            slate.Set("areaTiles", Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile));
            slate.Set("areaRadius", tuning.areaRadius);
            slate.Set("deadlineDays", (deadlineTicks / (float)GenDate.TicksPerDay).ToString("0"));
            slate.Set("memberPercent", tuning.memberFraction.ToStringPercent());
            slate.Set("refusePenalty", tuning.refusePenalty);
        }

        /// <summary>A tile the unit could settle on, a fair journey from the base over passable ground.</summary>
        public static bool TryFindArea(PlanetTile from, ContractTuning tuning, out PlanetTile tile)
        {
            return TileFinder.TryFindPassableTileWithTraversalDistance(from, tuning.areaDistance.min, tuning.areaDistance.max, out tile,
                t => TileFinder.IsValidTileForNewSettlement(t) && !Find.WorldObjects.AnyWorldObjectAt(t)
                    && !Find.Maps.Any(m => Redeployment.WithinArea(m.Tile, t, tuning.areaRadius)));
        }
    }
}
