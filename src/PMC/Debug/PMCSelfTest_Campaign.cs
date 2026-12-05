using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace PMC
{
    /// <summary>Self-test: campaigns (Intel, stages, missions, the assault, Rotating Out).</summary>
    public static partial class PMCSelfTest
    {
        // Saved for the after-load check.
        private static string campaignOperation;
        private static int campaignStage = -1;
        private static int campaignPool = -1;
        private static int campaignMissionId = -1;
        private static int campaignWins = -1;
        private static int campaignHistory = -1;
        private static PlanetTile campaignFOB = PlanetTile.Invalid;

        private static int IntelOn(Map map) => map.listerThings.ThingsOfDef(PMC_DefOf.PMC_Intel).Sum(t => t.stackCount);

        private static void ClearIntel(Map map)
        {
            foreach (Thing t in map.listerThings.ThingsOfDef(PMC_DefOf.PMC_Intel).ToList())
                t.Destroy();
        }

        private static string SuccessSignal(Quest q) =>
            q?.PartsListForReading.OfType<QuestPart_QuestEnd>().FirstOrDefault(p => p.outcome == QuestEndOutcome.Success)?.inSignal;

        private static string FailSignal(Quest q) => q?.PartsListForReading.OfType<QuestPart_PMCStandingPenalty>().FirstOrDefault()?.inSignal;

        private static bool Resolves(Quest q)
        {
            string text = q?.description.ToString();
            return !text.NullOrEmpty() && !text.Contains("ERR") && !text.Contains("[");
        }

        private static Pawn SpawnEnemy(PawnKindDef kind, Faction faction, Map map, IntVec3 near)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, forceGenerateNewPawn: true, canGeneratePawnRelations: false));
            IntVec3 cell = CellFinder.RandomClosewalkCellNear(near, map, 8);
            GenSpawn.Spawn(pawn, cell, map);
            return pawn;
        }

        private static void Discard(Pawn pawn)
        {
            if (pawn == null)
                return;
            pawn.Corpse?.Destroy();
            if (!pawn.Destroyed)
                pawn.Destroy();
        }

        private static void RunCampaign(Pawn officer, Pawn soldier, Pawn follower, Map map)
        {
            CampaignManager manager = CampaignManager.Current;
            Check(manager != null && CampaignManager.Def != null, "the game tracks campaigns");
            if (manager == null)
                return;
            Faction pmc = PMCFaction.Faction;
            int standing = Standing.Value;
            Standing.Set(100);
            manager.ResetForTest();
            ClearIntel(map);
            int now = Find.TickManager.TicksGame;

            // ---- before the first campaign ----
            manager.Update(now);
            Check(manager.Phase == CampaignPhase.NotStarted && manager.NextOpenTick > now && !manager.DropsActive,
                $"the first campaign is scheduled after signing ({(manager.NextOpenTick - now) / (float)GenDate.TicksPerDay:0.0} days)");
            Faction rival = PMCFaction.All.FirstOrDefault(f => ContractTarget.IsTargetable(f) && CampaignManager.IsValidTarget(f));
            if (rival != null)
            {
                Pawn early = SpawnEnemy(PMC_DefOf.PMC_Veteran, rival, map, officer.Position);
                IntelDrops.Notify_Fell(early);
                Check(IntelOn(map) == 0 && !manager.HasRolled(early), "no Intel drops before the first campaign");
                Discard(early);
            }

            // ---- opening ----
            Faction chosen = CampaignManager.ChooseTarget(null);
            Check(chosen != null && CampaignManager.IsValidTarget(chosen), $"HQ finds a campaign target ({chosen?.Name ?? "none"})");
            if (rival != null)
                Check(PMCFaction.IsRival(chosen), "a rival company is the preferred target");
            if (!manager.Open())
            {
                Skip("campaigns: no faction on this world qualifies as a target");
                Standing.Set(standing);
                return;
            }
            Faction target = manager.Target;
            CampaignDef def = CampaignManager.Def;
            var middle = manager.Stages.Skip(1).Take(manager.Stages.Count - 2).ToList();
            Check(manager.InCampaign && manager.Stages.Count >= def.MinStageCount && manager.Stages.Count <= def.MaxStageCount && manager.Stages[0] == def.firstMission
                && manager.Stages[manager.Stages.Count - 1] == def.lastMission && middle.Distinct().Count() == middle.Count
                && middle.All(def.middleMissions.Contains), $"a campaign opens with a full track ({string.Join(", ", manager.Stages.Select(s => s.defName))})");
            Check(manager.CostOf(0) == def.stageCosts[0] && manager.CostOf(manager.Stages.Count - 1) == def.stageCosts.Last(),
                $"the track starts and ends on the def's costs ({string.Join("/", Enumerable.Range(0, manager.Stages.Count).Select(manager.CostOf))})");
            var draws = Enumerable.Range(0, 40).Select(_ => CampaignManager.PickMiddleMissions(middle)).ToList();
            Check(draws.All(d => !new HashSet<QuestScriptDef>(d).SetEquals(middle)) && draws.Select(d => d.Count).Distinct().Count() > 1,
                $"the next campaign never repeats this one's middle missions, and track lengths vary ({string.Join(",", draws.Select(d => d.Count).Distinct())})");
            Check(manager.OperationName?.StartsWith("Operation ") == true, $"the campaign has an operation name ({manager.OperationName})");
            Check(manager.Pool == 0 && manager.Mission == null && !manager.StageUnlocked, "nothing is unlocked without Intel");

            int aimed = 0;
            for (int i = 0; i < 200; i++)
            {
                using (ContractTarget.Roll())
                    aimed += ContractTarget.Target == target ? 1 : 0;
            }
            Check(aimed > 110 && aimed < 190, $"contracts mostly fight the campaign target ({aimed} of 200)");

            // ---- drops ----
            if (rival != null)
            {
                Pawn veteran = SpawnEnemy(PMC_DefOf.PMC_Veteran, rival, map, officer.Position);
                int before = IntelOn(map);
                veteran.Kill(null);
                Check(IntelOn(map) == before + 1 && manager.HasRolled(veteran), "a rival NCO killed drops Intel where they fall");
                Discard(veteran);

                Pawn downed = SpawnEnemy(PMC_DefOf.PMC_Officer, rival, map, officer.Position);
                before = IntelOn(map);
                IntelDrops.Notify_Fell(downed);
                IntelDrops.Notify_Fell(downed);
                Check(IntelOn(map) == before + 1, "a pawn rolls for Intel only once (downed, then killed)");
                Discard(downed);

                PawnKindDef contractor = DefDatabase<PawnKindDef>.GetNamed("PMC_Contractor");
                IntelDrops.ForceChance = false;
                Pawn unlucky = SpawnEnemy(contractor, rival, map, officer.Position);
                before = IntelOn(map);
                IntelDrops.Notify_Fell(unlucky);
                Check(IntelOn(map) == before, "a rival fighter without luck drops nothing");
                IntelDrops.ForceChance = true;
                Pawn lucky = SpawnEnemy(contractor, rival, map, officer.Position);
                IntelDrops.Notify_Fell(lucky);
                Check(IntelOn(map) == before + 1, "a rival fighter's lucky roll drops one Intel");
                Discard(unlucky);
                Discard(lucky);
            }
            else
            {
                Skip("intel drops from rival companies (no rival company on this world)");
            }
            IntelDrops.ForceChance = true;
            Faction bystander = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && !f.Hidden && !f.defeated
                && !PMCFaction.IsPMC(f) && f != target && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && f.def.basicMemberKind != null);
            if (bystander != null)
            {
                Pawn other = SpawnEnemy(bystander.def.basicMemberKind, bystander, map, officer.Position);
                int before = IntelOn(map);
                if (other.royalty == null || other.royalty.AllTitlesForReading.Count == 0)
                {
                    IntelDrops.Notify_Fell(other);
                    Check(IntelOn(map) == before, $"fighters of a faction outside the campaign drop nothing ({bystander.Name})");
                }
                Discard(other);
            }
            IntelDrops.ForceChance = null;
            Check(PlanManager.IntelDropFactor() >= 1f && PMC_DefOf.PMC_Intelligence.EffectsAt(PlanTier.Comprehensive).intelDropFactor > 1.5f,
                "an Intelligence estimate raises the drop chance");

            // ---- contract rewards ----
            Quest contract = Contracts.Generate(PMC_DefOf.PMC_DefendFOB, rival: target);
            if (contract != null)
            {
                int amount;
                using (ContractTarget.Force(target))
                    amount = CampaignRewards.Attach(contract);
                Check(def.targetContractIntel.min <= amount && amount <= def.targetContractIntel.max
                    && contract.PartsListForReading.OfType<QuestPart_Choice>().All(c => c.choices.All(o => o.rewards.OfType<Reward_PMCIntel>().Any())),
                    $"a contract against the campaign target carries {amount} Intel, listed in every reward option");
                Check(CampaignRewards.Attach(contract) == 0, "Intel is attached to a contract only once");
                AcceptQuest(contract, officer);
                Find.SignalManager.SendSignal(new Signal(SuccessSignal(contract) ?? "none"));
                var reward = contract.PartsListForReading.OfType<QuestPart_PMCIntelReward>().FirstOrDefault();
                Check(contract.State == QuestState.EndedSuccess && reward?.Delivered == true, "a won contract sends its Intel");
            }
            else
            {
                Skip("campaign contract reward (Defend the FOB can't run against the target here)");
            }

            // ---- analysis and unlocking ----
            ClearIntel(map);
            Thing stack = ThingMaker.MakeThing(PMC_DefOf.PMC_Intel);
            stack.stackCount = 3;
            GenPlace.TryPlaceThing(stack, officer.Position, map, ThingPlaceMode.Near);
            stack = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_Intel).FirstOrDefault();
            Check(new Alert_UnanalyzedIntel().GetReport().active, "unanalyzed Intel on the base raises an alert");
            Verse.AI.Job job = stack != null ? JobDriver_AnalyzeIntel.MakeJob(officer, stack) : null;
            Check(job != null && job.def == PMC_DefOf.PMC_AnalyzeIntelJob && job.count == stack.stackCount, "an officer's analyze order carries the whole stack");
            Check(!Membership.IsOfficer(soldier) && !Membership.IsOfficer(follower), "only officers may analyze (not soldiers or followers)");
            ClearIntel(map);
            manager.AddIntel(3);
            Check(manager.Pool == 3 && !manager.StageUnlocked && manager.Mission == null, "analyzed Intel below the first stage's cost waits in the pool");
            manager.AddIntel(2);
            Quest recon = manager.Mission;
            Check(manager.StageUnlocked && manager.Pool == 5 - manager.CostOf(0) && recon?.root == def.firstMission,
                $"reaching the cost unlocks Reconnaissance and keeps the rest ({manager.Pool} left)");
            if (recon == null)
            {
                Skip("campaign missions (Reconnaissance can't run on this world)");
                FinishCampaign(manager, standing);
                return;
            }

            // ---- Reconnaissance ----
            Site op = recon.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>().FirstOrDefault();
            Check(op != null && op.parts.Any(p => p.def == PMC_DefOf.PMC_ObservationPostSite) && op.Faction == target, "Reconnaissance sends the unit to an observation post");
            Check(recon.PartsListForReading.OfType<QuestPart_PMCMarkEnemyFOB>().Any() && recon.PartsListForReading.OfType<QuestPart_Incident>().Any(),
                "Reconnaissance has an enemy patrol and marks the FOB");
            Check(Resolves(recon), "Reconnaissance description resolves");
            AcceptQuest(recon, officer);
            Check(OperationOrder.Eligible(recon), "a campaign mission can take an Operation Order");
            Find.SignalManager.SendSignal(new Signal(SuccessSignal(recon) ?? "none"));
            Check(recon.State == QuestState.EndedSuccess && manager.EnemyFOB != null && manager.EnemyFOB.Spawned && manager.FOBTile.Valid,
                "winning Reconnaissance marks the enemy FOB on the world map");
            Check(manager.EnemyFOB?.GetInspectString().Contains("PMC_EnemyFOBNotAuthorized".Translate()) == true, "the FOB is not yet open to assault");
            int tiles = manager.FOBTile.Valid ? Find.WorldGrid.TraversalDistanceBetween(map.Tile, manager.FOBTile) : -1;
            Check(tiles >= 2 && tiles <= 20, $"the enemy FOB is some days' march from the base ({tiles} tiles)");
            manager.Update(Find.TickManager.TicksGame);
            Check(manager.Stage == 1 && manager.StageWonTicks.Count == 1 && manager.Mission == null, "the stage is won and the track moves on");

            // ---- the middle stages: one fails, lapses, then wins; the rest win ----
            for (int stage = 1; stage < manager.Stages.Count - 1; stage++)
            {
                int cost = manager.CostOf(stage);
                manager.SetPoolForTest(0);
                manager.AddIntel(cost);
                Quest mission = manager.Mission;
                QuestScriptDef script = manager.Stages[stage];
                if (mission == null)
                {
                    Skip($"{script.defName} can't run on this world");
                    manager.DebugWinStage();
                    continue;
                }
                CheckMission(mission, script, target);
                if (stage == 1)
                {
                    AcceptQuest(mission, officer);
                    Find.SignalManager.SendSignal(new Signal(FailSignal(mission) ?? "none"));
                    manager.Update(Find.TickManager.TicksGame);
                    Check(mission.State == QuestState.EndedFailed && manager.Stage == stage && !manager.StageUnlocked && manager.Pool == (int)(cost * def.failRefund)
                        && Standing.Value == 100 - ContractTuning.For(script).failPenalty,
                        $"losing {script.defName} costs standing and refunds half its Intel ({manager.Pool}, standing {Standing.Value})");
                    Standing.Set(100);
                    manager.AddIntel(cost - manager.Pool);
                    Quest lapsed = manager.Mission;
                    if (lapsed != null)
                    {
                        lapsed.acceptanceExpireTick = Find.TickManager.TicksGame;
                        lapsed.QuestTick();
                        manager.Update(Find.TickManager.TicksGame);
                        Check(lapsed.State == QuestState.EndedOfferExpired && manager.StageUnlocked && manager.Mission == null && manager.Pool == 0
                            && manager.ReofferTick > Find.TickManager.TicksGame, "a lapsed mission comes back later at no Intel cost");
                        Check(Standing.Value == 100 - PMC_DefOf.PMC_Command.penaltyIgnoredMission, $"ignoring a campaign mission costs a little standing ({Standing.Value})");
                        Standing.Set(100);
                        manager.OfferMission();
                    }
                    mission = manager.Mission;
                    if (mission == null)
                    {
                        manager.DebugWinStage();
                        continue;
                    }
                }
                AcceptQuest(mission, officer);
                Find.SignalManager.SendSignal(new Signal(SuccessSignal(mission) ?? "none"));
                manager.Update(Find.TickManager.TicksGame);
                Check(mission.State == QuestState.EndedSuccess && manager.Stage == stage + 1, $"winning {script.defName} completes stage {stage + 1}");
            }

            // ---- Assault the FOB ----
            int last = manager.Stages.Count - 1;
            manager.SetPoolForTest(0);
            manager.AddIntel(manager.CostOf(last));
            Quest assault = manager.Mission;
            Check(manager.Stage == last && assault?.root == def.lastMission, "the last stage offers the assault on the FOB");
            if (assault != null)
            {
                Site fob = assault.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>().FirstOrDefault();
                Check(fob != null && fob.Tile == manager.FOBTile && fob.parts[0].def == PMC_DefOf.PMC_EnemyFOBSite
                    && fob.parts[0].things.Any(t => t.def == PMC_DefOf.PMC_EnemyCommandPost), "the assault targets the marked FOB and its command post");
                Check(assault.PartsListForReading.OfType<QuestPart_Incident>().Count() >= 1 && assault.PartsListForReading.OfType<QuestPart_PassAll>().Any(),
                    "the FOB calls in reinforcements, and every force must be beaten");
                Check(Resolves(assault), "assault description resolves");
                float firstGarrison = fob?.parts[0].parms.threatPoints ?? 0f;
                Check(manager.EnemyFOB?.GetInspectString().Contains("PMC_EnemyFOBAuthorized".Translate()) == true, "the FOB marker reads as authorized");
                AcceptQuest(assault, officer);
                manager.Update(Find.TickManager.TicksGame);
                Check(manager.EnemyFOB == null, "the marker gives way to the assault site");
                Find.SignalManager.SendSignal(new Signal(FailSignal(assault) ?? "none"));
                manager.Update(Find.TickManager.TicksGame);
                Check(assault.State == QuestState.EndedFailed && UnityEngine.Mathf.Approximately(manager.GarrisonFactor, def.garrisonGrowth)
                    && manager.EnemyFOB != null && manager.EnemyFOB.Spawned && manager.Pool == (int)(manager.CostOf(last) * def.failRefund),
                    $"a lost assault leaves the FOB standing and stronger ({manager.GarrisonFactor:0.00})");
                Standing.Set(90);
                manager.AddIntel(manager.CostOf(last) - manager.Pool);
                assault = manager.Mission;
                if (assault != null)
                {
                    Site again = assault.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>().FirstOrDefault();
                    Check(again != null && again.parts[0].parms.threatPoints > 0f, $"the next assault faces a garrison ({again?.parts[0].parms.threatPoints:0} vs {firstGarrison:0})");
                    AcceptQuest(assault, officer);
                    Find.SignalManager.SendSignal(new Signal(SuccessSignal(assault) ?? "none"));
                    int favor = officer.royalty.GetFavor(pmc);
                    manager.Update(Find.TickManager.TicksGame);
                    Check(assault.State == QuestState.EndedSuccess && manager.Wins == 1 && manager.History.Count == 1 && !manager.InCampaign
                        && manager.EnemyFOB == null, "taking the FOB wins the campaign");
                    Check(officer.royalty.GetFavor(pmc) == favor + def.campaignBonus && Standing.Value == 90 + def.winStanding,
                        $"the win pays every member a bonus and raises standing ({officer.royalty.GetFavor(pmc) - favor}, standing {Standing.Value})");
                    Check(manager.Phase == CampaignPhase.AwaitingRedeploy || manager.Phase == CampaignPhase.StandingDown,
                        $"a win sends the unit to a new sector or stands it down ({manager.Phase})");
                    EndRedeployOrder(manager);
                    Check(manager.Phase == CampaignPhase.StandingDown && manager.NextOpenTick > Find.TickManager.TicksGame
                        && manager.NextOpenTick - Find.TickManager.TicksGame <= def.standDownDays.max * GenDate.TicksPerDay + 1,
                        "after the move, a short stand-down before the next campaign");
                    Check(manager.DropsActive, "Intel still drops between campaigns");
                }
            }

            // ---- retargeting keeps a valid target when there's no other ----
            manager.DebugOpenNow();
            Faction kept = manager.Target;
            if (kept != null && CampaignManager.ChooseTarget(kept) == kept)
                Check(!manager.Retarget() && manager.Target == kept, "retargeting with no other enemy keeps the target");

            RunRotation(manager, officer, map);
            FinishCampaign(manager, standing);
        }

        /// <summary>
        /// Every mission site's map, generated for real: the depot's caches, the officer and bodyguard, the convoy and
        /// the FOB's command post must all spawn, owned by the target. Missions not drawn on this track are generated
        /// on their own. Each quest is withdrawn and its map removed afterwards.
        /// </summary>
        private static void RunCampaignSites(CampaignManager manager, Faction target, Pawn officer)
        {
            CampaignDef def = CampaignManager.Def;
            var scripts = new List<QuestScriptDef>(def.middleMissions) { def.lastMission };
            foreach (QuestScriptDef script in scripts)
            {
                if (script.root is QuestNode_Root_PMCDefendFOB)
                    continue;
                Quest quest = Contracts.Generate(script, rival: target);
                if (quest == null)
                {
                    Skip($"{script.defName}: site map (can't run on this world)");
                    continue;
                }
                CampaignRewards.Attach(quest, againstTarget: true);
                if (script != def.lastMission && !manager.Stages.Contains(script))
                    CheckMission(quest, script, target);
                AcceptQuest(quest, officer);
                Site site = quest.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>().FirstOrDefault();
                Map map = null;
                try
                {
                    map = site != null && site.Spawned ? GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile, site.def) : null;
                    if (map == null)
                    {
                        Fail($"{script.defName}: the site's map could not be generated");
                        continue;
                    }
                    switch (quest.root.root)
                    {
                        case QuestNode_Root_PMCDepotStrike _:
                            var filter = quest.PartsListForReading.OfType<QuestPart_Filter_AllThingsHackedOrDestroyed>().First();
                            List<Thing> caches = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_EnemySupplyCache);
                            Check(caches.Count == filter.things.Count && caches.All(c => c.Faction == target && filter.things.Contains(c)),
                                $"depot strike: all {caches.Count} marked caches stand in the outpost, the target's");
                            break;
                        case QuestNode_Root_PMCHighValueTarget _:
                            Pawn hvt = quest.PartsListForReading.OfType<QuestPart_PMCHighValueTarget>().First().target;
                            Check(hvt.Spawned && hvt.Map == map && hvt.GetLord() != null, $"high-value target: the officer is at the outpost ({hvt.LabelShort})");
                            break;
                        case QuestNode_Root_PMCConvoyAmbush _:
                            int animals = map.mapPawns.SpawnedPawnsInFaction(target).Count(p => p.RaceProps.Animal);
                            Check(animals >= 2 && GenHostility.AnyHostileActiveThreatToPlayer(map), $"convoy ambush: the escort and {animals} pack animals are on the road");
                            break;
                        case QuestNode_Root_PMCAssaultFOB _:
                            Thing post = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_EnemyCommandPost).FirstOrDefault();
                            Check(post != null && post.Faction == target && post.DrawColor.IndistinguishableFrom(target.Color),
                                "assault: the FOB's command post stands in it, in the target's color");
                            break;
                    }
                }
                catch (System.Exception e)
                {
                    Fail($"{script.defName}: site map threw {e}");
                }
                finally
                {
                    quest.End(QuestEndOutcome.Unknown, sendLetter: false);
                    // Map generation queues a rebuild of the map's draw layers for when this long event ends; removing
                    // the map before that runs leaves the rebuild sweeping a disposed map. So remove it afterwards.
                    Map generated = map;
                    Site owner = site;
                    LongEventHandler.ExecuteWhenFinished(() =>
                    {
                        if (generated != null && Find.Maps.Contains(generated))
                        {
                            generated.mapDrawer.RegenerateEverythingNow();
                            Current.Game.DeinitAndRemoveMap(generated, notifyPlayer: false);
                        }
                        if (owner != null && owner.Spawned)
                            owner.Destroy();
                    });
                }
            }
        }

        /// <summary>
        /// Before the save: no pawn may keep a family relation to a pawn that won't be saved, or the reference fails
        /// to resolve on load. Pawns our quests hold back until their site's map exists count as saved, and vanilla's
        /// tale-only pawns (<see cref="SelfTestTalePawns"/>) are left out.
        /// </summary>
        private static void CheckRelationsBeforeSave()
        {
            int talesBefore = SelfTestTalePawns.Generated.Count;
            TaleData_Pawn.GenerateRandom(humanLike: true);
            Check(SelfTestTalePawns.Generated.Count == talesBefore + 1, $"vanilla's tale-only pawns are recognised ({talesBefore} to {SelfTestTalePawns.Generated.Count})");
            var held = new HashSet<Pawn>(Find.QuestManager.QuestsListForReading
                .SelectMany(q => q.PartsListForReading.OfType<QuestPart_PMCSpawnSitePawns>()).SelectMany(p => p.pawns));
            var bad = new List<string>();
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.Concat(held).Distinct())
            {
                if (pawn.relations == null)
                    continue;
                foreach (DirectPawnRelation relation in pawn.relations.DirectRelations)
                {
                    Pawn other = relation.otherPawn;
                    // Vanilla's tale-only pawns (a book's random author) are never saved by vanilla either; it drops
                    // relations to them on load, so they are not ours to keep.
                    if (other == null || PMCGameComponent.WillBeSaved(other) || held.Contains(other) || SelfTestTalePawns.Generated.Contains(other))
                        continue;
                    bad.Add($"{pawn.ThingID} ({pawn.kindDef?.defName}, {pawn.Faction?.Name}) -{relation.def.defName}-> {other.ThingID} "
                        + $"({other.kindDef?.defName}, {other.Faction?.Name}, destroyed {other.Destroyed}, discarded {other.Discarded}, dead {other.Dead})");
                }
            }
            Check(bad.Count == 0, $"no pawn is related to a pawn that won't be saved ({bad.Count}){(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(6)) : "")}");
        }

        /// <summary>Parts each kind of middle mission must have.</summary>
        private static void CheckMission(Quest mission, QuestScriptDef script, Faction target)
        {
            Site site = mission.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>().FirstOrDefault();
            var split = mission.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().FirstOrDefault();
            Check(split != null && split.pool > 0 && FailSignal(mission) != null && mission.InvolvedFactions.Contains(PMCFaction.Faction),
                $"{script.defName}: a company contract with a pool and a failure penalty ({split?.pool})");
            Check(Resolves(mission), $"{script.defName}: description resolves");
            Check(mission.PartsListForReading.OfType<QuestPart_PMCIntelReward>().Any(), $"{script.defName}: carries Intel");
            switch (mission.root.root)
            {
                case QuestNode_Root_PMCDepotStrike _:
                    var filter = mission.PartsListForReading.OfType<QuestPart_Filter_AllThingsHackedOrDestroyed>().FirstOrDefault();
                    Check(site?.Faction == target && filter != null && filter.things.Count >= 3 && filter.things.All(t => t.def == PMC_DefOf.PMC_EnemySupplyCache),
                        $"depot strike: an enemy outpost with {filter?.things.Count} caches to destroy");
                    break;
                case QuestNode_Root_PMCHighValueTarget _:
                    var hvt = mission.PartsListForReading.OfType<QuestPart_PMCHighValueTarget>().FirstOrDefault();
                    var visitors = mission.PartsListForReading.OfType<QuestPart_PMCSpawnSitePawns>().FirstOrDefault();
                    Check(hvt?.target != null && hvt.target.Faction == target && visitors != null && visitors.pawns.Contains(hvt.target) && visitors.pawns.Count > 1,
                        $"high-value target: a named officer of the target with a bodyguard ({hvt?.target?.LabelShort})");
                    break;
                case QuestNode_Root_PMCConvoyAmbush _:
                    var convoy = mission.PartsListForReading.OfType<QuestPart_PMCSpawnSitePawns>().FirstOrDefault();
                    List<Pawn> animals = convoy?.pawns.Where(p => p.RaceProps.Animal).ToList() ?? new List<Pawn>();
                    Check(site?.Faction == target && animals.Count >= 2 && animals.All(a => a.inventory.innerContainer.Any)
                        && convoy.pawns.Any(p => p.RaceProps.Humanlike), $"convoy ambush: an escort and {animals.Count} loaded pack animals (site {site?.Faction?.Name}, escort {convoy?.pawns.Count(p => p.RaceProps.Humanlike)}, loads {string.Join("/", animals.Select(a => a.inventory.innerContainer.Count))})");
                    break;
                case QuestNode_Root_PMCDefendFOB _:
                    int waves = mission.PartsListForReading.OfType<QuestPart_Incident>().Count();
                    Check(waves >= 2 && waves <= 3, $"counterattack: {waves} waves on the base");
                    break;
            }
        }

        /// <summary>Ends a redeployment order a campaign win issued, so the stand-down starts (and later checks see no open order).</summary>
        private static void EndRedeployOrder(CampaignManager manager)
        {
            Quest order = manager.RedeployOrder;
            if (order != null && (order.State == QuestState.NotYetAccepted || order.State == QuestState.Ongoing))
                order.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
            manager.Update(Find.TickManager.TicksGame);
        }

        private static void RunRotation(CampaignManager manager, Pawn officer, Map map)
        {
            CampaignDef def = CampaignManager.Def;
            if (!ModsConfig.RoyaltyActive)
            {
                Skip("Rotating Out (needs Royalty)");
                return;
            }
            manager.DebugSetWins(def.campaignsToRotate - 1);
            if (!manager.InCampaign)
                manager.DebugOpenNow();
            for (int i = manager.Stage; i < manager.Stages.Count; i++)
                manager.DebugWinStage();
            Quest offer = manager.RotationOffer;
            Check(manager.Wins == def.campaignsToRotate && offer != null && manager.Phase == CampaignPhase.AwaitingRotation,
                $"the third won campaign offers Rotating Out, and the redeployment waits ({manager.Phase})");
            if (offer == null)
                return;
            var shuttles = offer.PartsListForReading.OfType<QuestPart_PMCRedeployShuttles>().FirstOrDefault();
            Check(shuttles?.waitJob == PMC_DefOf.PMC_RotationWait && offer.PartsListForReading.OfType<QuestPart_PMCRotationEnd>().Any()
                && offer.PartsListForReading.OfType<QuestPart_Incident>().Count() >= 1, "Rotating Out sends shuttles, a parting shot and an ending");
            Check(Resolves(offer), "Rotating Out description resolves");

            // Declined: the unit stays, moves on, and HQ asks again later.
            offer.acceptanceExpireTick = Find.TickManager.TicksGame;
            manager.Update(Find.TickManager.TicksGame);
            Check(manager.RotationOffer == null && manager.NextRotationTick > Find.TickManager.TicksGame + 25 * GenDate.TicksPerDay
                && manager.Phase != CampaignPhase.AwaitingRotation, $"a declined rotation is offered again later, and the redeployment goes ahead ({manager.Phase})");
            EndRedeployOrder(manager);

            // Accepted, but the shuttles leave without any member: a failed rotation, no credits.
            Quest second = manager.OfferRotation();
            if (second != null)
            {
                AcceptQuest(second, officer);
                var end = second.PartsListForReading.OfType<QuestPart_PMCRotationEnd>().First();
                end.Finish();
                Check(second.State == QuestState.EndedFailed && !ShipCountdown.CountingDown, "shuttles leaving with no member fail the rotation without ending the game");
                manager.Update(Find.TickManager.TicksGame);
                Check(manager.RotationOffer == null, "HQ will offer Rotating Out again after a stranded one");
            }
        }

        /// <summary>Leaves a campaign under way for the save/load check: the FOB found, stage 2 offered, some Intel in the pool.</summary>
        private static void FinishCampaign(CampaignManager manager, int standing)
        {
            if (manager.DebugOpenNow())
            {
                manager.SetPoolForTest(0);
                manager.AddIntel(CampaignManager.Current.CostOf(0));
                Quest recon = manager.Mission;
                if (recon != null)
                {
                    AcceptQuest(recon, Find.AnyPlayerHomeMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(Membership.IsOfficer));
                    Find.SignalManager.SendSignal(new Signal(SuccessSignal(recon) ?? "none"));
                }
                else
                {
                    manager.DebugWinStage();
                }
                manager.Update(Find.TickManager.TicksGame);
                manager.AddIntel(CampaignManager.Current.CostOf(1) + 2);
            }
            campaignOperation = manager.OperationName;
            campaignStage = manager.Stage;
            campaignPool = manager.Pool;
            campaignMissionId = manager.Mission?.id ?? -1;
            campaignWins = manager.Wins;
            campaignHistory = manager.History.Count;
            campaignFOB = manager.FOBTile;
            Standing.Set(standing);
        }

        private static void CheckCampaignAfterLoad()
        {
            CampaignManager manager = CampaignManager.Current;
            if (campaignStage < 0 || manager == null)
            {
                Skip("after load: campaign (none was left under way)");
                return;
            }
            Check(manager.InCampaign && manager.OperationName == campaignOperation && manager.Stage == campaignStage && manager.Pool == campaignPool,
                $"after load: the campaign, its stage and Intel pool persisted ({manager.OperationName}, stage {manager.Stage + 1}, pool {manager.Pool})");
            Check(manager.Wins == campaignWins && manager.History.Count == campaignHistory, "after load: won campaigns and their history persisted");
            Check(manager.FOBTile == campaignFOB && (!campaignFOB.Valid || manager.EnemyFOB != null && manager.EnemyFOB.Spawned),
                "after load: the enemy FOB marker persisted");
            Check(campaignMissionId < 0 || manager.Mission?.id == campaignMissionId, "after load: the open mission persisted");
            Check(manager.Stages.Count >= CampaignManager.Def.MinStageCount && manager.CostOf(manager.Stages.Count - 1) == CampaignManager.Def.stageCosts.Last() && manager.Target != null, "after load: the track and target persisted");

            // Real site maps last: nothing is saved after this, and each map is removed once its queued events have run.
            Pawn officer = PawnsFinder.AllMaps_FreeColonistsSpawned.FirstOrDefault(Membership.IsOfficer);
            if (manager.Target != null && officer != null)
                RunCampaignSites(manager, manager.Target, officer);
            else
                Skip("campaign site maps (no target or no officer after load)");
        }
    }
}
