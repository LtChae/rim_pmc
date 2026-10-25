using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Hold Position: occupy a contested position nearby and hold it for some days against recurring raids.
    /// The clock starts when the unit arrives (the site's map is generated). Leaving early, or not arriving in
    /// time, fails the contract. Members on the site when the clock runs out share the pay.
    /// Slate in: asker, points; map (optional).
    /// </summary>
    public class QuestNode_Root_PMCHoldPosition : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && PMC_DefOf.PMC_HoldPositionSite != null && map != null
                && ContractGen.TryFindEnemy(out _)
                && TileFinder.TryFindNewSiteTile(out _, map.Tile, tuning.siteDistance.min, tuning.siteDistance.max);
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
            ContractGen.TryFindEnemy(out Faction enemy);
            slate.Set("enemyFaction", enemy);

            TileFinder.TryFindNewSiteTile(out PlanetTile tile, map.Tile, tuning.siteDistance.min, tuning.siteDistance.max);
            var partParms = new SitePartParams { points = points, threatPoints = points };
            // The site belongs to the enemy, so its recurring raids come from them.
            Site site = QuestGen_Sites.GenerateSite(Gen.YieldSingle(new SitePartDefWithParams(PMC_DefOf.PMC_HoldPositionSite, partParms)), tile, enemy);
            slate.Set("site", site);
            quest.SpawnWorldObject(site);

            string arrived = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
            string left = QuestGenUtility.HardcodedSignalWithQuestID("site.MapRemoved");
            string late = QuestGenUtility.HardcodedSignalWithQuestID("reachTimeout");
            string held = QuestGenUtility.HardcodedSignalWithQuestID("positionHeld");

            int reachTicks = (int)(tuning.reachDays * GenDate.TicksPerDay);
            quest.WorldObjectTimeout(site, reachTicks, inSignalDisable: arrived, outSignalsCompleted: new List<string> { late });

            int firstRaid = (int)(tuning.firstRaidHours.RandomInRange * GenDate.TicksPerHour);
            quest.StartRecurringRaids(site, tuning.raidIntervalHours, firstRaid, arrived);

            // Bad intel: the site's recurring raids are sized by the game, not by us, so the surprise is an extra
            // force HQ never reported, hitting the position soon after the unit arrives.
            if (ContractGen.RollBadIntel(tuning, out float factor))
            {
                int surprise = (int)(tuning.badIntelDelayHours.RandomInRange * GenDate.TicksPerHour);
                quest.Delay(surprise, () =>
                {
                    quest.Raid(site, points * factor, enemy);
                    ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelHold", lookTargets: new object[] { site });
                }, inSignalEnable: arrived, inSignalDisable: left);
            }

            int holdTicks = (int)(tuning.holdDays.RandomInRange * GenDate.TicksPerDay);
            quest.Delay(holdTicks, null, inSignalEnable: arrived, inSignalDisable: left, outSignalComplete: held,
                expiryInfoPart: "PMC_HoldTimeLeft".Translate(), expiryInfoPartTip: "PMC_HoldTimeLeftTip".Translate());

            quest.AddPart(new QuestPart_PMCStopSiteRaids { inSignal = held, site = site });
            ContractGen.AddPayout(quest, site, held, ContractGen.PerformancePool(tuning));
            quest.End(QuestEndOutcome.Success, inSignal: held, sendStandardLetter: true);

            ContractGen.FailOn(quest, left, tuning);
            ContractGen.FailOn(quest, late, tuning);

            slate.Set("siteTiles", Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile));
            slate.Set("reachDays", tuning.reachDays.ToString("0.#"));
            slate.Set("holdDays", (holdTicks / (float)GenDate.TicksPerDay).ToString("0.#"));
        }
    }
}
