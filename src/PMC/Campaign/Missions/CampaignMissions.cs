using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>Generation pieces shared by the campaign's mission roots.</summary>
    public static class CampaignMissions
    {
        /// <summary>Common setup: map, points (x the tuning's factor), reward value, enemy. Returns the points.</summary>
        public static float Begin(ContractTuning tuning, out Map map, out Faction enemy)
        {
            Slate slate = QuestGen.slate;
            map = slate.Get<Map>("map") ?? QuestGen_Get.GetMap();
            slate.Set("map", map);
            float points = slate.Get("points", 0f) * tuning.pointsFactor.RandomInRange;
            slate.Set("points", points);
            QuestScriptDefOf.Util_GetDefaultRewardValueFromPoints.Run();
            ContractGen.TryFindEnemy(out enemy);
            slate.Set("enemyFaction", enemy);
            slate.Set("operation", CampaignManager.Current?.OperationName ?? "");
            return points;
        }

        /// <summary>A site tile at the tuning's distance from the base.</summary>
        public static bool TryFindTile(Map map, ContractTuning tuning, out PlanetTile tile) =>
            TileFinder.TryFindNewSiteTile(out tile, map.Tile, tuning.siteDistance.min, tuning.siteDistance.max);

        /// <summary>Outposts need points enough for the owner's settlement garrison.</summary>
        public static float OutpostPoints(Faction faction, float points) =>
            Mathf.Max(points, faction.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Settlement) * 1.05f);

        /// <summary>A combat group of the faction at these points (at least its smallest group).</summary>
        public static List<Pawn> CombatGroup(Faction faction, float points, PlanetTile tile) =>
            PawnGroupMakerUtility.GeneratePawns(new PawnGroupMakerParms
            {
                groupKind = PawnGroupKindDefOf.Combat,
                faction = faction,
                tile = tile,
                points = Mathf.Max(points, faction.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat) * 1.05f)
            }).ToList();

        /// <summary>Whether a site can run against the faction: it must field a combat group and keep settlements.</summary>
        public static bool CanFight(Faction faction) =>
            faction != null && faction.def.pawnGroupMakers != null && faction.def.pawnGroupMakers.Any(m => m.kindDef == PawnGroupKindDefOf.Combat);

        public static bool CanHoldOutpost(Faction faction) =>
            CanFight(faction) && faction.def.pawnGroupMakers.Any(m => m.kindDef == PawnGroupKindDefOf.Settlement);

        /// <summary>The faction's strongest combat kind (its officer), for a high-value target.</summary>
        public static PawnKindDef OfficerKind(Faction faction)
        {
            if (PMCFaction.IsPMC(faction))
                return PMC_DefOf.PMC_Officer;
            return faction.def.pawnGroupMakers.Where(m => m.kindDef == PawnGroupKindDefOf.Combat).SelectMany(m => m.options)
                .Select(o => o.kind).Where(k => k.RaceProps.Humanlike).MaxByWithFallback(k => k.combatPower);
        }
    }

    /// <summary>
    /// Reconnaissance: a detachment holds an observation post for a day, in the direction of the enemy FOB, while an
    /// enemy patrol finds it. Success marks the FOB on the world map. Built like Hold Position.
    /// </summary>
    public class QuestNode_Root_PMCRecon : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && map != null && ContractGen.TryFindEnemy(out Faction enemy) && CampaignMissions.CanFight(enemy)
                && CampaignMissions.TryFindTile(map, tuning, out _);
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);
            float points = CampaignMissions.Begin(tuning, out Map map, out Faction enemy);

            // The FOB first, then the post closest to it: the observers watch the enemy's approaches.
            PlanetTile fob = CampaignManager.FindFOBTile(enemy);
            PlanetTile tile = PlanetTile.Invalid;
            float best = float.MaxValue;
            for (int i = 0; i < 10; i++)
            {
                if (!TileFinder.TryFindNewSiteTile(out PlanetTile candidate, map.Tile, tuning.siteDistance.min, tuning.siteDistance.max, tileFinderMode: TileFinderMode.Random)
                    || candidate == fob)
                {
                    continue;
                }
                float dist = fob.Valid ? Find.WorldGrid.ApproxDistanceInTiles(candidate, fob) : Rand.Value;
                if (dist < best)
                {
                    best = dist;
                    tile = candidate;
                }
            }
            if (!tile.Valid)
                CampaignMissions.TryFindTile(map, tuning, out tile);

            var partParms = new SitePartParams { points = points, threatPoints = points };
            Site site = QuestGen_Sites.GenerateSite(Gen.YieldSingle(new SitePartDefWithParams(PMC_DefOf.PMC_ObservationPostSite, partParms)), tile, enemy);
            slate.Set("site", site);
            quest.SpawnWorldObject(site);

            string arrived = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
            string left = QuestGenUtility.HardcodedSignalWithQuestID("site.MapRemoved");
            string late = QuestGenUtility.HardcodedSignalWithQuestID("reachTimeout");
            string done = QuestGenUtility.HardcodedSignalWithQuestID("reconDone");

            quest.WorldObjectTimeout(site, (int)(tuning.reachDays * GenDate.TicksPerDay), inSignalDisable: arrived, outSignalsCompleted: new List<string> { late });

            int holdTicks = (int)(tuning.holdDays.RandomInRange * GenDate.TicksPerDay);
            // One enemy patrol stumbles on the post at some point during the watch.
            bool badIntel = ContractGen.RollBadIntel(tuning, out float factor);
            int raidAt = (int)(tuning.firstRaidHours.RandomInRange * GenDate.TicksPerHour);
            quest.Delay(Mathf.Min(raidAt, holdTicks - GenDate.TicksPerHour), () =>
            {
                quest.Raid(site, points * factor, enemy);
                if (badIntel)
                    ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelRecon", lookTargets: new object[] { site });
            }, inSignalEnable: arrived, inSignalDisable: left);

            quest.Delay(holdTicks, null, inSignalEnable: arrived, inSignalDisable: left, outSignalComplete: done,
                expiryInfoPart: "PMC_ReconTimeLeft".Translate(), expiryInfoPartTip: "PMC_ReconTimeLeftTip".Translate());

            quest.AddPart(new QuestPart_PMCMarkEnemyFOB { inSignal = done, tile = fob });
            ContractGen.AddPayout(quest, site, done, ContractGen.PerformancePool(tuning));
            quest.End(QuestEndOutcome.Success, inSignal: done, sendStandardLetter: true);
            ContractGen.FailOn(quest, left, tuning);
            ContractGen.FailOn(quest, late, tuning);

            slate.Set("siteTiles", Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile));
            slate.Set("reachDays", tuning.reachDays.ToString("0.#"));
            slate.Set("holdDays", (holdTicks / (float)GenDate.TicksPerDay).ToString("0.#"));
        }
    }

    /// <summary>Depot strike: destroy every marked supply cache in an enemy outpost before the depot is moved.</summary>
    public class QuestNode_Root_PMCDepotStrike : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && map != null && ContractGen.TryFindEnemy(out Faction enemy) && CampaignMissions.CanHoldOutpost(enemy)
                && CampaignMissions.TryFindTile(map, tuning, out _);
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);
            float points = CampaignMissions.Begin(tuning, out Map map, out Faction enemy);
            ContractGen.RollBadIntel(tuning, out float factor);

            CampaignMissions.TryFindTile(map, tuning, out PlanetTile tile);
            int caches = tuning.caches.RandomInRange;
            var partParms = new SitePartParams
            {
                points = points,
                threatPoints = CampaignMissions.OutpostPoints(enemy, points * factor),
                stabilizerCount = caches,
                lootMarketValue = SitePartWorker_Outpost.ThreatPointsLootMarketValue.Evaluate(points)
            };
            Site site = QuestGen_Sites.GenerateSite(Gen.YieldSingle(new SitePartDefWithParams(PMC_DefOf.PMC_EnemyDepot, partParms)), tile, enemy);
            slate.Set("site", site);
            quest.SpawnWorldObject(site);

            string tag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID("cache");
            var things = new List<Thing>();
            var destroyed = new List<string>();
            for (int i = 0; i < site.parts[0].things.Count; i++)
            {
                Thing cache = site.parts[0].things[i];
                QuestUtility.AddQuestTag(ref cache.questTags, tag);
                string name = "cache" + i;
                slate.Set(name, cache);
                things.Add(cache);
                destroyed.Add(QuestGenUtility.HardcodedSignalWithQuestID(name + ".Destroyed"));
            }
            string anyGone = QuestGen.GenerateNewSignal("CacheDestroyed");
            string allGone = QuestGenUtility.HardcodedSignalWithQuestID("depotDestroyed");
            quest.SignalPassAny(null, destroyed, anyGone);
            var filter = new QuestPart_Filter_AllThingsHackedOrDestroyed { inSignal = anyGone, outSignal = allGone };
            filter.things.AddRange(things);
            quest.AddPart(filter);

            string arrived = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
            string late = QuestGenUtility.HardcodedSignalWithQuestID("depotMoved");
            quest.WorldObjectTimeout(site, (int)(tuning.reachDays * GenDate.TicksPerDay), outSignalsCompleted: new List<string> { late });
            if (factor > 1f)
                ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelDepot", inSignal: arrived, lookTargets: new object[] { site });

            ContractGen.AddPayout(quest, site, allGone, ContractGen.PerformancePool(tuning));
            quest.End(QuestEndOutcome.Success, inSignal: allGone, sendStandardLetter: true);
            ContractGen.FailOn(quest, late, tuning);

            slate.Set("siteTiles", Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile));
            slate.Set("cacheCount", caches);
            slate.Set("reachDays", tuning.reachDays.ToString("0.#"));
        }
    }

    /// <summary>
    /// High-value target: an enemy officer visits an outpost for a few days. Killing them wins; bringing them home as
    /// a prisoner wins more (QuestPart_PMCHighValueTarget).
    /// </summary>
    public class QuestNode_Root_PMCHighValueTarget : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && map != null && ContractGen.TryFindEnemy(out Faction enemy) && CampaignMissions.CanHoldOutpost(enemy)
                && CampaignMissions.OfficerKind(enemy) != null && CampaignMissions.TryFindTile(map, tuning, out _);
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);
            float points = CampaignMissions.Begin(tuning, out Map map, out Faction enemy);
            ContractGen.RollBadIntel(tuning, out float factor);

            CampaignMissions.TryFindTile(map, tuning, out PlanetTile tile);
            var partParms = new SitePartParams
            {
                points = points,
                threatPoints = CampaignMissions.OutpostPoints(enemy, points * factor),
                lootMarketValue = SitePartWorker_Outpost.ThreatPointsLootMarketValue.Evaluate(points)
            };
            Site site = QuestGen_Sites.GenerateSite(Gen.YieldSingle(new SitePartDefWithParams(PMC_DefOf.PMC_EnemyOutpost, partParms)), tile, enemy);
            slate.Set("site", site);
            quest.SpawnWorldObject(site);

            Pawn officer = PawnGenerator.GeneratePawn(new PawnGenerationRequest(CampaignMissions.OfficerKind(enemy), enemy, PawnGenerationContext.NonPlayer, tile,
                forceGenerateNewPawn: true, mustBeCapableOfViolence: true));
            slate.Set("hvt", officer);
            var visitors = new List<Pawn> { officer };
            visitors.AddRange(CampaignMissions.CombatGroup(enemy, points * tuning.escortPointsFactor * factor, tile));
            string arrived = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
            quest.AddPart(new QuestPart_PMCSpawnSitePawns { inSignal = arrived, pawns = visitors, radius = 6f });
            if (factor > 1f)
                ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelHVT", inSignal: arrived, lookTargets: new object[] { site });

            string killed = QuestGenUtility.HardcodedSignalWithQuestID("hvtKilled");
            string captured = QuestGenUtility.HardcodedSignalWithQuestID("hvtCaptured");
            string won = QuestGenUtility.HardcodedSignalWithQuestID("hvtDealtWith");
            string leaves = QuestGenUtility.HardcodedSignalWithQuestID("hvtLeft");
            quest.AddPart(new QuestPart_PMCHighValueTarget
            {
                target = officer,
                site = site,
                inSignalArrested = QuestGenUtility.HardcodedSignalWithQuestID("hvt.Arrested"),
                outSignalKilled = killed,
                outSignalCaptured = captured,
                captureBonusFactor = tuning.captureBonusFactor,
                captureIntel = CampaignManager.Def.captureIntel
            });
            quest.SignalPassAny(null, new List<string> { killed, captured }, won);
            // The visit is short. Once the officer is down or taken the timer no longer matters.
            int stayTicks = (int)(tuning.stayDays.RandomInRange * GenDate.TicksPerDay);
            quest.WorldObjectTimeout(site, stayTicks, inSignalDisable: QuestGenUtility.HardcodedSignalWithQuestID("hvt.Arrested"),
                outSignalsCompleted: new List<string> { leaves });

            ContractGen.AddPayout(quest, site, won, ContractGen.PerformancePool(tuning));
            quest.End(QuestEndOutcome.Success, inSignal: won, sendStandardLetter: true);
            ContractGen.FailOn(quest, leaves, tuning);

            slate.Set("siteTiles", Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile));
            slate.Set("stayDays", (stayTicks / (float)GenDate.TicksPerDay).ToString("0.#"));
            slate.Set("captureBonus", tuning.captureBonusFactor.ToStringPercent("0"));
            slate.Set("captureIntel", CampaignManager.Def.captureIntel);
        }
    }

    /// <summary>Convoy ambush: catch an enemy supply convoy halted on the road and defeat its escort.</summary>
    public class QuestNode_Root_PMCConvoyAmbush : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && map != null && ContractGen.TryFindEnemy(out Faction enemy) && CampaignMissions.CanFight(enemy)
                && CampaignMissions.TryFindTile(map, tuning, out _);
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);
            float points = CampaignMissions.Begin(tuning, out Map map, out Faction enemy);
            ContractGen.RollBadIntel(tuning, out float factor);

            CampaignMissions.TryFindTile(map, tuning, out PlanetTile tile);
            Site site = QuestGen_Sites.GenerateSite(Gen.YieldSingle(new SitePartDefWithParams(PMC_DefOf.PMC_ConvoySite,
                new SitePartParams { points = points, threatPoints = points })), tile, enemy);
            slate.Set("site", site);
            quest.SpawnWorldObject(site);

            var convoy = CampaignMissions.CombatGroup(enemy, points * factor, tile);
            int animals = tuning.packAnimals.RandomInRange;
            float lootPerAnimal = Mathf.Max(100f, slate.Get("rewardValue", 500f) * tuning.convoyLootFactor / Mathf.Max(1, animals));
            for (int i = 0; i < animals; i++)
            {
                Pawn animal = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Muffalo, enemy, PawnGenerationContext.NonPlayer, tile));
                var parms = new ThingSetMakerParams { totalMarketValueRange = new FloatRange(lootPerAnimal * 0.8f, lootPerAnimal * 1.2f) };
                foreach (Thing loot in ThingSetMakerDefOf.Reward_ItemsStandard.root.Generate(parms))
                {
                    if (!animal.inventory.innerContainer.TryAdd(loot))
                        loot.Destroy();
                }
                // The reward generator can come up empty at small values; a convoy always carries something.
                if (!animal.inventory.innerContainer.Any)
                {
                    Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                    silver.stackCount = Mathf.Max(1, Mathf.RoundToInt(lootPerAnimal));
                    animal.inventory.innerContainer.TryAdd(silver);
                }
                convoy.Add(animal);
            }
            string arrived = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
            quest.AddPart(new QuestPart_PMCSpawnSitePawns { inSignal = arrived, pawns = convoy, radius = 10f });
            if (factor > 1f)
                ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelConvoy", inSignal: arrived, lookTargets: new object[] { site });

            string won = QuestGenUtility.HardcodedSignalWithQuestID("site.AllEnemiesDefeated");
            string gone = QuestGenUtility.HardcodedSignalWithQuestID("convoyGone");
            quest.WorldObjectTimeout(site, (int)(tuning.reachDays * GenDate.TicksPerDay), inSignalDisable: arrived, outSignalsCompleted: new List<string> { gone });

            ContractGen.AddPayout(quest, site, won, ContractGen.PerformancePool(tuning));
            quest.End(QuestEndOutcome.Success, inSignal: won, sendStandardLetter: true);
            ContractGen.FailOn(quest, gone, tuning);

            slate.Set("siteTiles", Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile));
            slate.Set("reachDays", tuning.reachDays.ToString("0.#"));
        }
    }

    /// <summary>
    /// Assault the FOB: the campaign's finale, Defend the FOB from the other side. The unit storms the enemy's
    /// walled forward base where Reconnaissance found it, destroys its command post and defeats the garrison and
    /// the reinforcements it radios for.
    /// </summary>
    public class QuestNode_Root_PMCAssaultFOB : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && map != null && ContractGen.TryFindEnemy(out Faction enemy) && CampaignMissions.CanHoldOutpost(enemy);
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);
            CampaignManager manager = CampaignManager.Current;
            float points = CampaignMissions.Begin(tuning, out Map map, out Faction enemy);
            bool badIntel = ContractGen.RollBadIntel(tuning, out float factor);

            PlanetTile tile = manager != null && manager.FOBTile.Valid ? manager.FOBTile : CampaignManager.FindFOBTile(enemy);
            if (!tile.Valid)
                TileFinder.TryFindNewSiteTile(out tile, map.Tile, 5, 10);

            // The garrison is the unit's own Defend the FOB, doubled, and stronger after each failed assault.
            float fobPoints = points * ContractTuning.For(PMC_DefOf.PMC_DefendFOB).pointsFactor.Average;
            float garrison = Mathf.Max(points * tuning.garrisonFactor, fobPoints * tuning.minGarrisonFactor) * (manager?.GarrisonFactor ?? 1f);
            var partParms = new SitePartParams
            {
                points = points,
                threatPoints = CampaignMissions.OutpostPoints(enemy, garrison * factor),
                lootMarketValue = SitePartWorker_Outpost.ThreatPointsLootMarketValue.Evaluate(points)
            };
            Site site = QuestGen_Sites.GenerateSite(Gen.YieldSingle(new SitePartDefWithParams(PMC_DefOf.PMC_EnemyFOBSite, partParms)), tile, enemy);
            site.preventGravshipLanding = true;
            slate.Set("site", site);
            quest.SpawnWorldObject(site);

            Thing post = site.parts[0].things.FirstOrDefault(t => t.def == PMC_DefOf.PMC_EnemyCommandPost);
            slate.Set("commandPost", post);

            string arrived = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
            string left = QuestGenUtility.HardcodedSignalWithQuestID("site.MapRemoved");
            string late = QuestGenUtility.HardcodedSignalWithQuestID("assaultLate");
            string won = QuestGenUtility.HardcodedSignalWithQuestID("fobTaken");
            if (badIntel)
                ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelAssault", inSignal: arrived, lookTargets: new object[] { site });

            quest.WorldObjectTimeout(site, (int)(tuning.reachDays * GenDate.TicksPerDay), inSignalDisable: arrived, outSignalsCompleted: new List<string> { late });

            // The FOB radios for help soon after the unit arrives; the waves come in from the map edge.
            var conditions = new List<string>
            {
                QuestGenUtility.HardcodedSignalWithQuestID("commandPost.Destroyed"),
                QuestGenUtility.HardcodedSignalWithQuestID("site.AllEnemiesDefeated")
            };
            int waves = tuning.waves.RandomInRange;
            int delay = (int)(tuning.firstRaidHours.RandomInRange * GenDate.TicksPerHour);
            for (int i = 0; i < waves; i++)
            {
                string waveTag = "reinforcements" + i;
                bool first = i == 0;
                quest.Delay(delay, () =>
                {
                    quest.Raid(site, points * factor, enemy, tag: waveTag);
                    if (first)
                        quest.Letter(LetterDefOf.ThreatBig, label: "PMC_AssaultReinforcementsLabel".Translate(), text: "PMC_AssaultReinforcementsText".Translate(),
                            lookTargets: new object[] { site });
                }, inSignalEnable: arrived, inSignalDisable: left);
                conditions.Add(QuestPart_PMCWaveDefeated.Add(quest, waveTag));
                delay += (int)(tuning.raidIntervalHours.RandomInRange * GenDate.TicksPerHour);
            }
            quest.SignalPassAll(null, conditions, won);

            ContractGen.AddPayout(quest, site, won, ContractGen.PerformancePool(tuning));
            quest.End(QuestEndOutcome.Success, inSignal: won, sendStandardLetter: true);
            ContractGen.FailOn(quest, left, tuning);
            ContractGen.FailOn(quest, late, tuning);

            slate.Set("siteTiles", Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile));
            slate.Set("reachDays", tuning.reachDays.ToString("0.#"));
            slate.Set("waveCount", waves);
            slate.Set("campaignBonus", CampaignManager.Def.campaignBonus);
            slate.Set("winStanding", CampaignManager.Def.winStanding);
        }
    }
}
