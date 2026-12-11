using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>
    /// Development self-test. Runs once after a new game starts when the environment variable PMC_SELFTEST=1 is set
    /// (or from Debug actions â†’ Rim PMC). It changes the current colony, so use it only on throwaway test maps.
    /// Results go to the log as "[PMC selftest] PASS/FAIL ...".
    /// </summary>
    public static partial class PMCSelfTest
    {
        private const string SaveName = "PMC_SelfTest";

        private static int passed;
        private static int failed;
        private static int skipped;

        // Survive the reload (statics live as long as the process).
        private static bool awaitingLoadCheck;
        private static string officerId;
        private static string dischargedId;
        private static float savedDraftCost;
        private static float savedUpgradeCost;
        private static int redeployQuestId = -1;
        private static int redeployShips;
        private static int employerId = -1;
        private static int rivalId = -1;
        private static int qmRestockTick = -1;
        private const float SavedTarget = 0.42f;
        private const float SavedLevel = 0.33f;
        private const float SavedReadiness = 2.25f;
        private const float SavedDraftProgress = 5f;
        private const int SavedStanding = 80;

        public static bool RequestedByEnvironment => Environment.GetEnvironmentVariable("PMC_SELFTEST") == "1";

        public static bool AwaitingLoadCheck => awaitingLoadCheck;

        // ---- old-save migration: PMC_SELFTEST_LOAD=<save name> loads that save at startup and checks it ----

        private static bool awaitingMigrationCheck;

        public static bool AwaitingMigrationCheck => awaitingMigrationCheck;

        /// <summary>Called from the mod constructor: queues the load once the game has finished starting up.</summary>
        public static void ScheduleMigrationLoad()
        {
            string save = Environment.GetEnvironmentVariable("PMC_SELFTEST_LOAD");
            if (save.NullOrEmpty())
                return;
            awaitingMigrationCheck = true;
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame(save));
        }

        /// <summary>A save from before rival companies keeps its single company as the employer, with a color.</summary>
        public static void RunMigrationCheck()
        {
            awaitingMigrationCheck = false;
            passed = 0;
            failed = 0;
            skipped = 0;
            Log.Message("[PMC selftest] migration check starting");
            try
            {
                Faction employer = ServiceContract.Current?.Employer;
                List<Faction> companies = PMCFaction.All.ToList();
                Check(ServiceContract.Signed && employer != null && companies.Contains(employer),
                    $"migration: a company is the employer ({companies.Count} companies, employer {employer?.Name})");
                Check(employer?.color != null && CompanyColors.Palette.Any(c => c.IndistinguishableFrom(employer.color.Value)), "migration: the employer got a palette color");
                Check(employer != null && employer.RelationKindWith(Faction.OfPlayer) == FactionRelationKind.Ally && employer.allowRoyalFavorRewards,
                    "migration: the employer is still allied and pays Performance");
                Check(PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(Membership.IsMember), "migration: members kept their ranks");
                Check(Faction.OfEmpire == null || (companies.All(c => !c.HostileTo(Faction.OfEmpire)) && !Faction.OfEmpire.HostileTo(Faction.OfPlayer)),
                    $"migration: the companies and the colony are at peace with the Empire ({Faction.OfEmpire?.RelationKindWith(Faction.OfPlayer)})");
                Check(SupplyDrops.UniformColor.IndistinguishableFrom(employer?.Color ?? UnityEngine.Color.clear), "migration: issued uniforms take the employer's color");
                Quartermaster.EnsureAll();
                if (PMCGameComponent.Instance?.QuartermasterAway == true)
                    Skip("migration: quartermaster over every home map (called away in this save)");
                else
                    Check(Find.Maps.Where(m => m.IsPlayerHome).All(m => Quartermaster.ShipOver(m)?.Faction == employer), "migration: the quartermaster arrives over every home map");

                int patrols = Find.QuestManager.QuestsListForReading.Count(q => q.root == PMC_DefOf.PMC_Patrol && q.State == QuestState.Ongoing);
                int repaired = PatrolWaypoints.RepairStalled();
                int stillOngoing = Find.QuestManager.QuestsListForReading.Count(q => q.root == PMC_DefOf.PMC_Patrol && q.State == QuestState.Ongoing);
                Check(PatrolWaypoints.RepairStalled() == 0,
                    $"migration: stalled Patrols repaired ({patrols} ongoing, {repaired} vanished waypoints counted as swept, {stillOngoing} still ongoing)");
                CampaignManager campaign = CampaignManager.Current;
                if (campaign != null && campaign.InCampaign)
                    Check(Enumerable.Range(0, campaign.Stages.Count).All(i => campaign.CostOf(i) > 0),
                        $"migration: the open campaign's track has its costs ({string.Join("/", Enumerable.Range(0, campaign.Stages.Count).Select(campaign.CostOf))})");
                // An order the old timed schedule issued still plays out; no new one comes outside a won campaign.
                Quest order = Redeployment.Current?.PendingOrder;
                Check(Redeployment.Current != null && (order == null || Find.QuestManager.QuestsListForReading.Contains(order)),
                    $"migration: redeployment state loads (open order: {order?.name ?? "none"}, campaign {campaign?.Phase})");
            }
            catch (Exception e)
            {
                Fail("migration exception: " + e);
            }
            Finish();
        }

        /// <param name="saveAndReload">Also save to "PMC_SelfTest", reload it and check the PMC state survived.</param>
        public static void Run(bool saveAndReload)
        {
            passed = 0;
            failed = 0;
            skipped = 0;
            Log.Message("[PMC selftest] starting");
            redeployQuestId = -1;
            try
            {
                RunAll();
                CheckRelationsBeforeSave();
                if (saveAndReload && failed == 0)
                {
                    Log.Message($"[PMC selftest] phase 1 results: {passed} ok / {failed} bad; saving to {SaveName} and reloading");
                    awaitingLoadCheck = true;
                    GameDataSaveLoader.SaveGame(SaveName);
                    GameDataSaveLoader.LoadGame(SaveName);
                    return;
                }
            }
            catch (Exception e)
            {
                Fail("exception: " + e);
            }
            Finish();
        }

        public static void RunAfterLoad()
        {
            awaitingLoadCheck = false;
            try
            {
                CheckAfterLoad();
                CheckScenarioStart();
            }
            catch (Exception e)
            {
                Fail("exception after load: " + e);
            }
            // The Unit tab can only be drawn inside OnGUI, so its check runs on the next repaint, then finishes.
            awaitingUiCheck = true;
        }

        private static bool awaitingUiCheck;

        /// <summary>Called from PMCGameComponent.GameComponentOnGUI: draws every Unit sub-tab once and opens the real tab.</summary>
        public static void OnGUI()
        {
            if (!awaitingUiCheck || UnityEngine.Event.current.type != UnityEngine.EventType.Repaint)
                return;
            awaitingUiCheck = false;
            try
            {
                var area = new UnityEngine.Rect(0f, 0f, 990f, 560f);
                Widgets.BeginGroup(area);
                DrawPage("Plans", () => new UnitTab_Plans().Draw(area));
                DrawPage("Roster", () => new UnitTab_Roster().Draw(area));
                DrawPage("Supply", () => new UnitTab_Supply().Draw(area));
                DrawPage("Campaign", () => new UnitTab_Campaign().Draw(area));
                Widgets.EndGroup();
                Find.MainTabsRoot.SetCurrentTab(PMC_DefOf.PMC_Unit, playSound: false);
                Check(Find.WindowStack.IsOpen<MainTabWindow_Unit>(), "the Unit tab opens");
                Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
            }
            catch (Exception e)
            {
                Fail("exception in the Unit tab check: " + e);
            }
            Finish();
        }

        private static void DrawPage(string name, Action draw)
        {
            try
            {
                draw();
                Check(true, $"the Unit tab's {name} page draws");
            }
            catch (Exception e)
            {
                Fail($"the Unit tab's {name} page throws: {e}");
            }
            Verse.Text.Font = GameFont.Small;
            Verse.Text.Anchor = UnityEngine.TextAnchor.UpperLeft;
            UnityEngine.GUI.color = UnityEngine.Color.white;
        }

        /// <summary>Accepts like the player: picks the first reward of any open reward choice first (vanilla logs an error otherwise).</summary>
        private static void AcceptQuest(Quest quest, Pawn by)
        {
            // Snapshot: choosing adds the chosen reward's parts to the quest.
            foreach (QuestPart_Choice choice in quest.PartsListForReading.OfType<QuestPart_Choice>().ToList())
            {
                if (choice.choices.Count > 0)
                    choice.Choose(choice.choices[0]);
            }
            quest.Accept(by);
        }

        private static void Finish()
        {
            string skips = skipped > 0 ? $" ({skipped} skipped: not possible on this world)" : "";
            Log.Message(failed == 0
                ? $"[PMC selftest] done: all {passed} checks ok{skips}"
                : $"[PMC selftest] done: {passed} ok, {failed} BAD{skips}");
        }

        private static Pawn FindPawn(string id) =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.FirstOrDefault(p => p.ThingID == id);

        private static void CheckAfterLoad()
        {
            Faction pmc = PMCFaction.Faction;
            Check(ServiceContract.Signed && pmc?.allowRoyalFavorRewards == true, "after load: the service contract persisted");
            Check(pmc != null && Standing.Value == SavedStanding && pmc.RelationKindWith(Faction.OfPlayer) == FactionRelationKind.Ally,
                $"after load: standing kept and company still allied ({Standing.Value})");
            Faction rival = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.loadID == rivalId);
            Check(pmc != null && pmc.loadID == employerId && rival != null && PMCFaction.IsRival(rival), "after load: employer and rival persisted");
            Check(rival != null && rival.HostileTo(Faction.OfPlayer) && rival.HostileTo(pmc) && rival.color != null
                && !rival.Color.IndistinguishableFrom(pmc.Color), "after load: the rival is still hostile and keeps its own color");
            Pawn officer = FindPawn(officerId);
            Check(officer != null && Membership.RankOf(officer) == PMC_DefOf.PMC_SecondLieutenant, "after load: officer rank persisted");
            Check(officer?.royalty?.HasPermit(PMC_DefOf.PMC_EmergencySupplies, pmc) == true, "after load: company permit persisted");
            Pawn discharged = FindPawn(dischargedId);
            DischargeRecord record = PMCGameComponent.Instance?.PeekDischargeRecord(discharged);
            Check(record != null && record.rank == PMC_DefOf.PMC_Private && record.performance == 7, "after load: discharge record persisted");
            PMCGameComponent comp = PMCGameComponent.Instance;
            int foodPolicies = Current.Game.foodRestrictionDatabase.AllFoodRestrictions.Count;
            FoodPolicy followerFood = comp.FollowerFoodPolicy();
            Check(Current.Game.foodRestrictionDatabase.AllFoodRestrictions.Count == foodPolicies, "after load: follower food policy kept as a single copy");
            if (discharged?.foodRestriction != null)
                Check(discharged.foodRestriction.CurrentFoodPolicy == followerFood, "after load: discharged pawn still on follower food policy");
            Thing issued = Find.AnyPlayerHomeMap.listerThings.ThingsOfDef(PMC_DefOf.PMC_ProteinBase).FirstOrDefault();
            Check(issued != null && CompIssued.IsIssued(issued), "after load: issued marker persisted");

            Need_Drill drill = DrillRules.NeedOf(officer);
            Check(drill != null && UnityEngine.Mathf.Abs(drill.Target - SavedTarget) < 0.001f && UnityEngine.Mathf.Abs(drill.CurLevel - SavedLevel) < 0.01f,
                $"after load: Drill level and target persisted ({drill?.CurLevel:0.00} / {drill?.Target:0.00})");
            PlanManager plans = comp.Plans;
            Plan training = plans.ActivePlan(PMC_DefOf.PMC_TrainingPlan);
            Check(training != null && UnityEngine.Mathf.Abs(training.readinessDays - SavedReadiness) < 0.02f && training.tier == PlanTier.Solid,
                $"after load: active plan, its readiness and tier persisted ({training?.readinessDays:0.00}, {training?.tier})");
            Check(plans.Draft?.def == PMC_DefOf.PMC_DefensivePosture && plans.Draft.tier == PlanTier.Comprehensive && !plans.Draft.upgrade
                && UnityEngine.Mathf.Approximately(plans.Draft.progress, SavedDraftProgress)
                && UnityEngine.Mathf.Approximately(plans.Draft.cost, savedDraftCost), "after load: the draft, its tier, progress and locked cost persisted");
            PlanDraft setAside = plans.SuspendedDraft;
            Check(setAside?.def == PMC_DefOf.PMC_TrainingPlan && setAside.upgrade && setAside.fromTier == PlanTier.Solid && setAside.tier == PlanTier.Comprehensive
                && UnityEngine.Mathf.Approximately(setAside.cost, savedUpgradeCost), "after load: a set-aside upgrade draft kept its tiers and cost");
            Check(plans.ProducedPerDay(officer) > 0f, "after load: staff-hour history persisted");
            Check(new MainButtonWorker_UnitTab { def = PMC_DefOf.PMC_Unit }.Visible == ServiceContract.Signed, "the Unit tab shows only while signed");
            if (redeployQuestId < 0)
            {
                Skip("after load: redeployment (no order was issued on this world)");
            }
            else
            {
                Quest order = Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.id == redeployQuestId);
                var shuttles = order?.PartsListForReading.OfType<QuestPart_PMCRedeployShuttles>().FirstOrDefault();
                Check(order != null && order.State == QuestState.Ongoing && QuestPart_PMCRedeployChoice.Of(order)?.chosen == QuestPart_PMCRedeployChoice.Transport.Shuttles
                    && shuttles?.Ships.Count == redeployShips && shuttles.area != null && shuttles.area.Spawned,
                    $"after load: redeployment order, its transport choice and shuttles persisted ({shuttles?.Ships.Count} of {redeployShips})");
            }
            QuartermasterShip ship = Quartermaster.ShipOver(Find.AnyPlayerHomeMap);
            Check(ship != null && ship.Faction == pmc && ship.CanTradeNow && ship.NextRestockTick == qmRestockTick && Scrip.CountIn(ship.Goods) > 0,
                "after load: the quartermaster is still in orbit with its stock");
            Check(comp.NextDropLost && !comp.QuartermasterAway, "after load: a pending lost drop persisted");
            CheckCampaignAfterLoad();
            RunPatrolWaypointMap();
        }

        private static void CheckScenarioStart()
        {
            Map map = Find.AnyPlayerHomeMap;
            // The save/load checks have already set one officer's target (SavedTarget); every other member is at the default.
            List<float> startTargets = map.mapPawns.FreeColonistsSpawned.Select(p => p.needs?.TryGetNeed<Need_Drill>()).Where(n => n != null)
                .Select(n => n.Target).ToList();
            Check(startTargets.Count > 0 && startTargets.All(t => UnityEngine.Mathf.Approximately(t, 0.25f) || UnityEngine.Mathf.Approximately(t, SavedTarget)),
                $"starting members have a 25% Drill target ({string.Join(", ", startTargets.Select(t => t.ToString("0.00")))})");
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
                MembershipActions.DischargeDishonorable(p);
            int flagpoles = map.listerBuildings.AllBuildingsColonistOfDef(PMC_DefOf.PMC_Flagpole).Count;

            // The scenario's starting kind: every contractor can fight and carries the issued rifle.
            PawnKindDef fieldKind = DefDatabase<PawnKindDef>.GetNamed("PMC_FieldContractor");
            var sample = new List<Pawn>();
            for (int i = 0; i < 10; i++)
                sample.Add(PawnGenerator.GeneratePawn(new PawnGenerationRequest(fieldKind, Faction.OfPlayer,
                    developmentalStages: DevelopmentalStage.Adult, canGeneratePawnRelations: false)));
            Check(sample.All(p => !p.WorkTagIsDisabled(WorkTags.Violent)), "field contractors are never incapable of violence");
            Check(sample.All(p => p.equipment?.Primary?.def.defName == "Gun_AssaultRifle"),
                $"field contractors carry the issued rifle ({string.Join(", ", sample.Select(p => p.equipment?.Primary?.def.defName ?? "none").Distinct())})");

            // Every contractor is generated in the whole kit (apparelRequired). Say why a piece is missing if one is.
            var bare = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                Pawn p = i < sample.Count ? sample[i] : PawnGenerator.GeneratePawn(new PawnGenerationRequest(fieldKind, Faction.OfPlayer,
                    developmentalStages: DevelopmentalStage.Adult, canGeneratePawnRelations: false));
                foreach (ThingDef req in fieldKind.apparelRequired)
                {
                    if (p.apparel.WornApparel.Any(a => a.def == req))
                        continue;
                    bare.Add($"{req.defName} on {p.LabelShort} (xenotype {p.genes?.Xenotype?.defName ?? "none"}, head {p.story?.headType?.defName}, " +
                        $"body {p.story?.bodyType?.defName}, hasParts {ApparelUtility.HasPartsToWear(p, req)}, canWear {req.apparel.PawnCanWear(p)}, " +
                        $"wears {string.Join("/", p.apparel.WornApparel.Select(a => a.def.defName))})");
                }
            }
            Check(bare.Count == 0, $"field contractors are generated in the whole kit (missing: {string.Join("; ", bare)})");

            // The uniform moodlet: the full issued kit in the uniform color, checked on an unspawned contractor.
            Pawn dressed = sample[2];
            foreach (Apparel a in dressed.apparel.WornApparel)
                SupplyDrops.DyeUniform(a);
            string Worn(Pawn p) => string.Join(", ", p.apparel.WornApparel.Select(a =>
            {
                CompColorable c = a.TryGetComp<CompColorable>();
                return c == null ? a.def.defName : $"{a.def.defName} ({(c.Active ? c.Color.ToString() : "undyed")})";
            }));
            Check(ThoughtWorker_InUniform.InUniform(dressed),
                $"a contractor in the full issued kit, dyed, is in uniform (wears {Worn(dressed)}; uniform color {SupplyDrops.UniformColor})");
            Apparel dyeable = dressed.apparel.WornApparel.FirstOrDefault(a => a.TryGetComp<CompColorable>() != null);
            dyeable?.SetColor(UnityEngine.Color.white, reportFailure: false);
            Check(dyeable != null && !ThoughtWorker_InUniform.InUniform(dressed), $"a uniform piece in the wrong color breaks the uniform ({dyeable?.def.defName})");
            SupplyDrops.DyeUniform(dyeable);
            Apparel removed = dressed.apparel.WornApparel.FirstOrDefault(a => Entitlement.Lines.Any(l => l.thing == a.def));
            if (removed != null)
                dressed.apparel.Remove(removed);
            Check(removed != null && !ThoughtWorker_InUniform.InUniform(dressed), "a uniform piece taken off breaks the uniform");

            // The company start: scrip instead of silver, and the research the quartermaster's console and beacon need.
            List<ScenPart> parts = DefDatabase<ScenarioDef>.GetNamed("PMC_FieldUnit").scenario.AllParts.ToList();
            List<ThingDef> startThings = parts.OfType<ScenPart_StartingThing_Defined>()
                .Select(p => HarmonyLib.Traverse.Create(p).Field("thingDef").GetValue<ThingDef>()).ToList();
            Check(startThings.Contains(Scrip.Def) && !startThings.Contains(ThingDefOf.Silver), "the company start brings scrip, not silver");
            Check(parts.OfType<ScenPart_StartingResearch>().Any(p => HarmonyLib.Traverse.Create(p).Field("project").GetValue<ResearchProjectDef>()?.defName == "MicroelectronicsBasics"),
                "the company start knows microelectronics (comms console and trade beacon)");

            // HQ recruits, the cheapest company soldier: uniform, helmet and rifle only, cheap enough for any site raid.
            Faction company = PMCFaction.Faction;
            float minRaid = company?.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat) ?? 0f;
            Check(company != null && minRaid <= 52.5f, $"a company can raid with the minimum site-raid points (cheapest {minRaid}, floor 52.5)");
            if (company != null)
            {
                var recruits = new List<Pawn>();
                for (int i = 0; i < 5; i++)
                    recruits.Add(PawnGenerator.GeneratePawn(new PawnGenerationRequest(PMC_DefOf.PMC_Recruit, company,
                        developmentalStages: DevelopmentalStage.Adult, canGeneratePawnRelations: false)));
                var kit = new HashSet<ThingDef>(PMC_DefOf.PMC_Recruit.apparelRequired);
                Check(recruits.All(p => p.apparel.WornApparel.All(a => kit.Contains(a.def)) && p.apparel.WornApparelCount == kit.Count
                        && p.equipment?.Primary?.def.defName == "Gun_AssaultRifle"),
                    $"recruits wear only the issued uniform and helmet and carry the rifle ({string.Join("; ", recruits.Select(p => string.Join(",", p.apparel.WornApparel.Select(a => a.def.defName)) + "+" + (p.equipment?.Primary?.def.defName ?? "none")).Distinct())})");
                foreach (Pawn p in recruits)
                    Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Discard);
            }

            // A real start: only quicktest drops instantly, so the scenario part runs while the unit and its loose kit
            // are still in their drop pods.
            List<Pawn> podded = sample.Take(2).ToList();
            foreach (Pawn p in sample.Skip(2))
                Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Discard);
            SupplyEntry uniformLine = Entitlement.Lines.FirstOrDefault(l => l.thing.IsApparel && l.thing.HasComp(typeof(CompColorable)));
            var podInfo = new ActiveTransporterInfo();
            foreach (Pawn p in podded)
                podInfo.innerContainer.TryAdd(p);
            Thing looseUniform = null;
            if (uniformLine != null)
            {
                looseUniform = ThingMaker.MakeThing(uniformLine.thing, uniformLine.thing.MadeFromStuff ? uniformLine.stuff ?? GenStuff.DefaultStuffFor(uniformLine.thing) : null);
                podInfo.innerContainer.TryAdd(looseUniform);
            }
            DropPodUtility.MakeDropPodAt(DropCellFinder.TradeDropSpot(map), map, podInfo);
            Check(podded.All(p => !p.Spawned) && map.mapPawns.FreeColonists.Contains(podded[0]), "scenario start: test pawns are still in their drop pod");

            new ScenPart_PMCUnit().PostGameStart();
            Check(podded.All(Membership.IsMember), "scenario start: colonists still in their drop pods join the unit");
            List<Apparel> poddedUniforms = podded.SelectMany(p => p.apparel.WornApparel)
                .Where(a => a.def == uniformLine?.thing).ToList();
            Check(poddedUniforms.Count > 0 && poddedUniforms.All(a => CompIssued.IsIssued(a) && a.DrawColor.IndistinguishableFrom(SupplyDrops.UniformColor)),
                $"scenario start: uniforms worn in the pods are issued and dyed ({poddedUniforms.Count})");
            Check(looseUniform != null && CompIssued.IsIssued(looseUniform) && looseUniform.DrawColor.IndistinguishableFrom(SupplyDrops.UniformColor),
                "scenario start: loose kit in the pods is issued and dyed");

            List<Pawn> colonists = map.mapPawns.FreeColonists.ToList();
            int officers = colonists.Count(Membership.IsOfficer);
            int enlistable = colonists.Count(p => Membership.IsSoldier(p) || Membership.IsOfficer(p));
            Check(officers == 1, $"scenario start: exactly one officer ({officers})");
            Check(enlistable >= 2, $"scenario start: the rest enlisted ({enlistable - officers} soldiers)");
            Check(map.listerBuildings.AllBuildingsColonistOfDef(PMC_DefOf.PMC_Flagpole).Count == flagpoles + 1, "scenario start: unit colors placed");
            Check(!map.listerBuildings.allBuildingsColonist.Any(b => b.def.defName == "PMC_SupplyBeacon"), "scenario start: no old supply beacon placed");
            Check(ServiceContract.Signed, "scenario start: under contract");
            Check(Find.LetterStack.LettersListForReading.Any(l => l.Label == "PMC_WelcomeLabel".Translate()), "scenario start: standing orders letter sent");

            CheckIssuedColors(map);
        }

        /// <summary>The colors are company property: never built or sold, and HQ replaces a lost set at a standing cost.</summary>
        private static void CheckIssuedColors(Map map)
        {
            ThingDef def = PMC_DefOf.PMC_Flagpole;
            Check(def.designationCategory == null && !def.building.IsDeconstructible && def.tradeability == Tradeability.None && def.Minifiable,
                "unit colors: not buildable, deconstructible or tradeable, but can be uninstalled");
            CommandState command = CommandState.Current;
            List<Thing> sets = new List<Thing>();
            foreach (Map m in Find.Maps.Where(m => m.IsPlayerHome))
            {
                sets.AddRange(m.listerBuildings.AllBuildingsColonistOfDef(def));
                var minified = new List<MinifiedThing>();
                ThingOwnerUtility.GetAllThingsRecursively(m, ThingRequest.ForGroup(ThingRequestGroup.MinifiedThing), minified);
                sets.AddRange(minified.Where(t => t.InnerThing?.def == def));
            }
            Check(sets.Count > 0 && UnitColors.HeldByUnit() && command.ColorsDueTick == CommandState.NotScheduled,
                $"unit colors: the unit holds its colors ({sets.Count} sets) and no replacement is due");

            Standing.Set(100);
            foreach (Thing set in sets)
                set.Destroy();
            int expected = System.Math.Max(PMC_DefOf.PMC_Command.standingFloor, 100 - sets.Count * PMC_DefOf.PMC_Command.penaltyColorsLost);
            Check(Standing.Value == expected, $"unit colors: each lost set costs standing (100 to {Standing.Value}, expected {expected})");
            Check(!UnitColors.HeldByUnit() && command.ColorsDueTick > Find.TickManager.TicksGame,
                "unit colors: HQ schedules a replacement once none are left");

            command.ForceColorsDue();
            command.UpdateColors(Find.TickManager.TicksGame);
            Check(UnitColors.HeldByUnit() && command.ColorsDueTick == CommandState.NotScheduled, "unit colors: HQ drops a replacement set when due");
            Standing.Set(100);
        }

        private static string OptionText(DiaOption option) => HarmonyLib.Traverse.Create(option).Field("text").GetValue<string>();

        private static void Check(bool condition, string what)
        {
            if (condition)
            {
                passed++;
                Log.Message("[PMC selftest] PASS " + what);
            }
            else
            {
                Fail(what);
            }
        }

        private static void Fail(string what)
        {
            failed++;
            Log.Warning("[PMC selftest] FAIL " + what);
        }

        /// <summary>A check that can't run on this world (the quicktest map and world are random). Counted in the summary.</summary>
        private static void Skip(string what)
        {
            skipped++;
            Log.Message("[PMC selftest] SKIP " + what);
        }

        /// <summary>State for the save/load check, set last so no later section clears it: one plan part-drained, a draft part-done.</summary>
        private static void PrepareSavedPlans()
        {
            PlanManager plans = PlanManager.Current;
            plans.ClearForTest();
            Plan saved = plans.AddActiveForTest(PMC_DefOf.PMC_TrainingPlan, PlanTier.Solid);
            saved.readinessDays = SavedReadiness;
            // An upgrade draft, set aside by the next draft, so both kinds are saved.
            plans.StartDraft(PMC_DefOf.PMC_TrainingPlan, PlanTier.Comprehensive);
            savedUpgradeCost = plans.Draft?.cost ?? -1f;
            plans.StartDraft(PMC_DefOf.PMC_DefensivePosture, PlanTier.Comprehensive);
            plans.Draft.progress = SavedDraftProgress;
            savedDraftCost = plans.Draft.cost;
        }

        private static void RunAll()
        {
            Faction pmc = PMCFaction.Faction;
            Check(pmc != null, "company faction exists");
            if (pmc == null)
                return;
            Faction player = Faction.OfPlayer;
            // Contract checks expect the briefed enemy; RunFortunes forces bad intel on its own contracts.
            ContractGen.ForceBadIntel = false;
            RunServiceContract(pmc);
            RunRivals(pmc);
            Check(pmc.GoodwillWith(player) == 100 && pmc.RelationKindWith(player) == FactionRelationKind.Ally, "signed company is allied at 100");
            // ---- standing (goodwill) ----
            CommandDef tuning = PMC_DefOf.PMC_Command;
            Check(UnityEngine.Mathf.Approximately(Standing.SupplyFactor, 1f), "full standing gives full supply");
            pmc.TryAffectGoodwillWith(player, -50, canSendMessage: false, canSendHostilityLetter: false);
            Check(Standing.Value <= 50 && pmc.RelationKindWith(player) == FactionRelationKind.Ally, $"a -50 hit lowers standing ({Standing.Value})");
            pmc.TryAffectGoodwillWith(player, -500, canSendMessage: false, canSendHostilityLetter: false);
            Check(Standing.Value == tuning.standingFloor && pmc.RelationKindWith(player) == FactionRelationKind.Ally && player.RelationKindWith(pmc) == FactionRelationKind.Ally,
                $"standing stops at the floor and the company stays an ally ({Standing.Value}, {pmc.RelationKindWith(player)})");
            Check(Standing.SupplyFactor < 0.55f, $"low standing thins supply ({Standing.SupplyFactor:0.00})");
            Standing.Penalize(5, null);
            Check(Standing.Value == tuning.standingFloor, "penalties respect the floor");
            Standing.Set(100);
            Check(Standing.Value == 100, "standing restored for the rest of the test");
            Check(pmc.def.RoyalTitlesAwardableInSeniorityOrderForReading.Count == 9, "ladder has 9 awardable ranks");

            Map map = Find.AnyPlayerHomeMap;
            // Start from a clean slate: discharge anyone already ranked, then use three fresh test colonists.
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
                MembershipActions.DischargeDishonorable(p);
            List<Pawn> candidates = new List<Pawn>();
            IntVec3 near = map.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position ?? map.Center;
            for (int i = 0; i < 3; i++)
            {
                // Commission checks need usable Intellectual and Social, which some backstories disable.
                Pawn fresh = null;
                for (int attempt = 0; attempt < 30 && (fresh == null || !CanLearnStaffSkills(fresh)); attempt++)
                {
                    fresh = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                        mustBeCapableOfViolence: true, developmentalStages: DevelopmentalStage.Adult, canGeneratePawnRelations: false));
                }
                GenSpawn.Spawn(fresh, CellFinder.RandomClosewalkCellNear(near, map, 5), map);
                candidates.Add(fresh);
            }
            Check(candidates.All(p => p.royalty != null && p.IsFreeNonSlaveColonist), "generated 3 adult test colonists");
            Pawn officer = candidates[0], soldier = candidates[1], follower = candidates[2];

            // ---- membership and capacity ----
            Check(Membership.IsFollower(soldier) && Membership.CanEnlist(soldier).Accepted, "colonist starts as an enlistable follower");
            Check(!Capacity.HasFreeSlot(), "no command slots without officers");
            MembershipActions.SetRank(officer, PMC_DefOf.PMC_SecondLieutenant);
            Check(Membership.IsOfficer(officer) && Capacity.Total() == Capacity.CommandPoints(officer) && Capacity.Total() >= 3, $"2Lt provides 3 slots, more if sociable ({Capacity.Total()})");
            MembershipActions.Enlist(soldier);
            Check(Membership.RankOf(soldier) == PMC_DefOf.PMC_Private && Membership.IsSoldier(soldier), "enlist gives private");
            Check(Capacity.Used() == 1, "soldier uses one slot");
            Check(soldier.royalty.GetCurrentTitleInFaction(pmc)?.conceited == false, "enlisted rank is never conceited");

            // ---- policies ----
            PMCGameComponent comp = PMCGameComponent.Instance;
            comp.RefreshPolicies(follower);
            comp.RefreshPolicies(soldier);
            if (follower.foodRestriction != null)
                Check(follower.foodRestriction.CurrentFoodPolicy == comp.FollowerFoodPolicy(), "follower gets follower food policy");
            if (follower.outfits != null)
                Check(follower.outfits.CurrentApparelPolicy == comp.FollowerApparelPolicy(), "follower gets follower apparel policy");
            Check(!comp.FollowerFoodPolicy().filter.Allows(PMC_DefOf.PMC_Ration), "follower food policy excludes rations");
            if (soldier.foodRestriction != null)
                Check(soldier.foodRestriction.CurrentFoodPolicy == Current.Game.foodRestrictionDatabase.DefaultFoodRestriction(), "soldier keeps default food policy");

            // ---- the gate and vanilla auto-update paths ----
            soldier.royalty.GainFavor(pmc, 200);
            Check(Membership.RankOf(soldier) == PMC_DefOf.PMC_Private, "Performance alone never promotes");
            soldier.royalty.GainFavor(pmc, -1);
            Check(Membership.RankOf(soldier) == PMC_DefOf.PMC_Private, "negative GainFavor does not auto-promote");
            Check(soldier.royalty.CanUpdateTitle(pmc), "eligible soldier reports CanUpdateTitle");
            Check(!RoyalTitleUtility.ShouldGetBestowingCeremonyQuest(soldier, pmc), "no vanilla ceremony for PMC (by faction)");
            Check(!RoyalTitleUtility.ShouldGetBestowingCeremonyQuest(soldier, out Faction ceremonyFaction) || !PMCFaction.IsPMC(ceremonyFaction), "no vanilla ceremony for PMC (any faction)");
            follower.royalty.GainFavor(pmc, 10);
            Check(Membership.IsFollower(follower), "Performance never enlists a follower");
            follower.royalty.SetFavor(pmc, 0);

            int steps = 0;
            while (MembershipActions.Promote(soldier) && steps < 20)
                steps++;
            Check(Membership.RankOf(soldier) == PMC_DefOf.PMC_SergeantMajor && steps == 3, $"promotions stop at the gate (SgtMaj after {steps})");
            Check(!soldier.royalty.CanUpdateTitle(pmc), "SgtMaj blocked from the officer track");
            Check(soldier.royalty.GetTitleAwardedWhenUpdating(pmc, 1000) == null, "no reachable title past the gate");
            int favorAtGate = soldier.royalty.GetFavor(pmc);
            Check(favorAtGate == 200 - 1 - 4 - 6 - 8, $"promotions spent their cost ({favorAtGate})");

            // ---- discharge and reinstatement ----
            MembershipActions.DischargeHonorable(soldier);
            Check(Membership.IsFollower(soldier) && Capacity.Used() == 0, "honorable discharge frees the slot");
            MembershipActions.Enlist(soldier);
            Check(Membership.RankOf(soldier) == PMC_DefOf.PMC_SergeantMajor && soldier.royalty.GetFavor(pmc) == favorAtGate, "re-enlisting reinstates rank and Performance");
            MembershipActions.DischargeDishonorable(soldier);
            MembershipActions.Enlist(soldier);
            Check(Membership.RankOf(soldier) == PMC_DefOf.PMC_Private && soldier.royalty.GetFavor(pmc) == 0, "dishonorable discharge wipes the record");

            // ---- quests ----
            var quest = new Quest();
            quest.AddPart(new QuestPart_GiveRoyalFavor { faction = pmc, giveToAccepter = true, amount = 4 });
            Check(!QuestUtility.CanPawnAcceptQuest(follower, quest), "follower blocked from a quest paying Performance");
            Check(QuestUtility.CanPawnAcceptQuest(soldier, quest), "member can accept a quest paying Performance");

            // ---- rituals ----
            Ideo ideo = officer.Ideo ?? player.ideos?.PrimaryIdeo;
            Check(ideo?.GetPrecept(DefDatabase<PreceptDef>.GetNamed("PMC_Enlistment")) != null, "enlistment ritual precept present in the colony ideo");
            Check(ideo?.GetPrecept(DefDatabase<PreceptDef>.GetNamed("PMC_PromotionParade")) != null, "promotion ritual precept present in the colony ideo");
            Thing flagpole = SpawnNear(PMC_DefOf.PMC_Flagpole, officer.Position, map);
            int ritualGizmos = flagpole?.GetGizmos().OfType<Command_Ritual>().Count() ?? 0;
            Check(ritualGizmos >= 3, $"flagpole offers enlistment, parade and commissioning ({ritualGizmos})");
            CompUnitColors colors = flagpole?.TryGetComp<CompUnitColors>();
            UnityEngine.Material glowMat = colors?.GlowMaterial;
            UnityEngine.Color.RGBToHSV(CompanyColors.Of(PMCFaction.Faction), out float companyHue, out _, out _);
            UnityEngine.Color.RGBToHSV(colors?.GlowColor ?? UnityEngine.Color.black, out float glowHue, out _, out float glowValue);
            UnityEngine.Material coreMat = colors?.GlowCoreMaterial;
            Check(coreMat != null && coreMat.mainTexture != null && coreMat != glowMat, "the colors have a separate white-hot core layer");
            Check(glowMat != null && glowMat.mainTexture != null && glowMat.shader == ShaderDatabase.MoteGlow
                && UnityEngine.Mathf.Abs(glowHue - companyHue) < 0.01f && glowValue > 0.99f, $"the colors glow brightly in the employer's hue ({colors?.GlowColor})");
            CompPMCColorsGlower light = flagpole?.TryGetComp<CompPMCColorsGlower>();
            UnityEngine.Color.RGBToHSV(light?.GlowColor.ToColor ?? UnityEngine.Color.black, out float lightHue, out _, out _);
            Check(light != null && light.Glows && UnityEngine.Mathf.Abs(lightHue - glowHue) < 0.01f, $"the colors light the ground in the same hue ({light?.GlowColor})");

            // Like a long-range scanner: placed under open sky only, and idle while roofed.
            Check(PMC_DefOf.PMC_Flagpole.PlaceWorkers.Any(w => w is PlaceWorker_NotUnderRoof) && !PMC_DefOf.PMC_Flagpole.canBeUsedUnderRoof,
                "the colors are placed only under open sky, and warn when roofed");
            if (flagpole != null && colors != null)
            {
                string boardLabel = "PMC_CommandRequestBoard".Translate();
                bool BoardDisabled() => flagpole.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == boardLabel)?.Disabled == true;
                map.roofGrid.SetRoof(flagpole.Position, RoofDefOf.RoofConstructed);
                light?.UpdateLit(map);
                bool roofedRituals = flagpole.GetGizmos().OfType<Command_Ritual>().All(c => c.Disabled);
                Check(!colors.CanUseNow.Accepted && SupplyDrops.DropPoint(map) != flagpole && BoardDisabled() && roofedRituals && light?.Glows == false
                        && !colors.CompInspectStringExtra().NullOrEmpty(),
                    $"roofed colors go dark: no drops, board or ceremonies ({colors.CanUseNow.Reason})");
                map.roofGrid.SetRoof(flagpole.Position, null);
                light?.UpdateLit(map);
                Check(colors.CanUseNow.Accepted && light?.Glows == true, "with the roof gone, the colors work again");
            }
            var officerRole = new RitualRole_PMCOfficer { id = "officer" };
            Check(officerRole.AppliesToPawn(officer, out _, flagpole) && !officerRole.AppliesToPawn(soldier, out _, flagpole), "only officers can preside");
            var enlistRole = new RitualRole_EnlistCandidate { id = "candidate" };
            Check(enlistRole.AppliesToPawn(follower, out _, flagpole) && !enlistRole.AppliesToPawn(soldier, out _, flagpole), "only followers can be enlistment candidates");

            // ---- supply ----
            Check(SupplyDrops.DropPoint(map)?.def == PMC_DefOf.PMC_Flagpole, "without a vanilla beacon, supplies drop at the colors");
            Thing tradeBeacon = SpawnNear(ThingDefOf.OrbitalTradeBeacon, officer.Position, map);
            CompPowerTrader beaconPower = tradeBeacon?.TryGetComp<CompPowerTrader>();
            if (beaconPower != null)
                beaconPower.PowerOn = false;
            Check(tradeBeacon != null && SupplyDrops.DropPoint(map)?.def == PMC_DefOf.PMC_Flagpole, "an unpowered trade beacon is passed over for the colors");
            if (beaconPower != null)
                beaconPower.PowerOn = true;
            Check(tradeBeacon != null && SupplyDrops.DropPoint(map) == tradeBeacon, "a powered orbital trade beacon takes the drops");
            if (ModsConfig.RoyaltyActive)
            {
                Thing landingBeacon = SpawnNear(ThingDefOf.ShipLandingBeacon, officer.Position, map);
                CompPowerTrader landingPower = landingBeacon?.TryGetComp<CompPowerTrader>();
                if (landingPower != null)
                    landingPower.PowerOn = true;
                Check(SupplyDrops.DropPoint(map) == tradeBeacon, "a trade beacon is preferred over a ship landing beacon");
                tradeBeacon?.Destroy();
                Check(landingBeacon != null && SupplyDrops.DropPoint(map) == landingBeacon, "a powered ship landing beacon takes the drops");
                landingBeacon?.Destroy();
            }
            else
            {
                tradeBeacon?.Destroy();
            }
            Check(SupplyDrops.DropPoint(map)?.def == PMC_DefOf.PMC_Flagpole, "with the beacons gone, drops return to the colors");
            int first = SupplyDrops.DeliverAll(sendLetter: false, instant: true);
            Check(first > 0, $"first delivery fills the shortfall ({first} items)");
            int second = SupplyDrops.DeliverAll(sendLetter: false, instant: true);
            Check(second == 0, $"second delivery finds no shortfall ({second} items)");
            Dictionary<ThingDef, int> stock = SupplyDrops.CountIssuedStock(map);
            stock.TryGetValue(PMC_DefOf.PMC_ProteinBase, out int protein);
            Check(protein >= 90, $"protein base authorized for 2 members is on the map ({protein})");
            stock.TryGetValue(PMC_DefOf.PMC_Ration, out int rations);
            Check(rations >= 7 && PMC_DefOf.PMC_Ration.HasComp(typeof(CompIssued)), $"about two days of field rations per member are issued ({rations} for 2 members)");
            Thing anyIssued = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_ProteinBase).FirstOrDefault(CompIssued.IsIssued);
            Check(anyIssued != null && PMC_DefOf.PMC_AllowIssued.Worker.Matches(anyIssued), "issued filter matches issued items");
            if (follower.outfits != null)
            {
                Thing issuedVest = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("Apparel_FlakVest")).FirstOrDefault(CompIssued.IsIssued);
                Check(issuedVest != null && !follower.outfits.CurrentApparelPolicy.filter.Allows(issuedVest), "follower apparel policy refuses issued kit");
            }

            // With Vanilla Apparel Expanded, its one-piece military uniform replaces the shirt and pants.
            ThingDef vaeUniform = DefDatabase<ThingDef>.GetNamedSilentFail("VAE_Apparel_MilitaryUniform");
            if (vaeUniform != null)
                Check(Entitlement.Lines.Any(l => l.thing == vaeUniform) && !Entitlement.Lines.Any(l => l.thing.defName == "Apparel_CollarShirt" || l.thing.defName == "Apparel_Pants"),
                    "VAE: military uniform replaces the issued shirt and pants");
            Thing issuedShirt = map.listerThings.ThingsOfDef(vaeUniform ?? DefDatabase<ThingDef>.GetNamed("Apparel_CollarShirt")).FirstOrDefault(CompIssued.IsIssued);
            Check(issuedShirt != null && issuedShirt.DrawColor.IndistinguishableFrom(CompanyColors.Of(PMCFaction.Faction)), "issued uniform is dyed the employer's color");
            bool ceLoaded = HarmonyLib.AccessTools.TypeByName("CombatExtended.CompProperties_AmmoUser") != null;
            Check(Entitlement.CombatExtendedActive == ceLoaded, $"CE detection matches CE's assembly being loaded ({ceLoaded})");
            if (Entitlement.CombatExtendedActive)
            {
                ThingDef ammo = Entitlement.CEAmmoFor(DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle"));
                Check(ammo != null, $"CE: issued rifle resolves to ammo ({ammo?.defName ?? "none"})");
                stock.TryGetValue(ammo ?? PMC_DefOf.PMC_Ration, out int rounds);
                Check(ammo != null && rounds >= 300, $"CE: ammo dropped for 2 members ({rounds} rounds)");
            }

            // ---- contracts ----
            Quest contract = Contracts.TryOffer(sendLetter: false);
            Check(contract != null, $"a PMC contract can be offered ({contract?.root?.defName ?? "none"})");
            Check(Membership.RankOf(pmc.leader) == PMC_DefOf.PMC_Colonel, "company leader holds the top rank");
            if (contract != null)
            {
                Check(!QuestUtility.CanPawnAcceptQuest(follower, contract) || !Patch_QuestUtility_CanPawnAcceptQuest.PaysPerformanceToAccepter(contract),
                    "contract paying Performance is closed to followers");
                Standing.Set(100);
                contract.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
                Check(Standing.Value == 100, "a withdrawn contract costs nothing");
            }
            Quest unanswered = Contracts.TryOffer(sendLetter: false);
            if (unanswered != null)
            {
                unanswered.acceptanceExpireTick = Find.TickManager.TicksGame;
                unanswered.QuestTick();
                Check(unanswered.State == QuestState.EndedOfferExpired && Standing.Value == 100 - PMC_DefOf.PMC_Command.penaltyIgnoredMission,
                    $"ignoring a contract costs a little standing ({Standing.Value})");
                Standing.Set(100);
            }

            RunCommand(officer, soldier, map);
            RunCommissions(officer, soldier);
            RunReplacements(officer);
            RunBoard(officer, flagpole, map);
            RunPermits(officer, soldier, follower);
            RunTraining(officer, soldier, follower, flagpole, map);
            RunContracts(officer, soldier, follower, map);
            RunScrip(officer, map);
            RunFortunes(officer, map);
            RunRations(soldier);
            RunNutrientBases(soldier);
            RunCampaign(officer, soldier, follower, map);
            RunRedeployment(officer, follower, map);
            PrepareSavedPlans();

            // ---- automatic discharges ----
            soldier.guest.SetGuestStatus(player, GuestStatus.Slave);
            Check(Membership.RankOf(soldier) == null, "enslaved member is discharged");

            // ---- state for the save/load check ----
            MembershipActions.Enlist(follower);
            follower.royalty.SetFavor(pmc, 7);
            MembershipActions.DischargeHonorable(follower);
            comp.RefreshPolicies(follower);
            officerId = officer.ThingID;
            dischargedId = follower.ThingID;
            Standing.Set(SavedStanding);
            comp.MarkNextDropLost("PMC_SupplyLossReason_ShotDown");
            ContractGen.ForceBadIntel = null;
        }

        /// <summary>
        /// Fortunes of war: a lost supply drop, the Quartermaster called away, and contracts with bad intel. Expects a
        /// signed colony with a drop point (the colors) and the Quartermaster in orbit; leaves the Quartermaster in orbit.
        /// </summary>
        private static void RunRations(Pawn eater)
        {
            ThingDef ration = PMC_DefOf.PMC_Ration, pack = ThingDefOf.MealSurvivalPack;
            Check(ration.GetStatValueAbstract(StatDefOf.Mass) < pack.GetStatValueAbstract(StatDefOf.Mass)
                && ration.BaseMarketValue < pack.BaseMarketValue
                && ration.GetStatValueAbstract(StatDefOf.DeteriorationRate) < pack.GetStatValueAbstract(StatDefOf.DeteriorationRate),
                "a ration is lighter, cheaper and slower to deteriorate than a survival meal");

            if (eater.story.traits.HasTrait(TraitDefOf.Ascetic))
            {
                Skip("ration fatigue (the eater is ascetic, so food never upsets them)");
                return;
            }
            MemoryThoughtHandler memories = eater.needs.mood.thoughts.memories;
            memories.RemoveMemoriesOfDef(PMC_DefOf.PMC_RationFatigue);
            void Eat() => ThingMaker.MakeThing(ration).Ingested(eater, 1f);
            Thought_Memory Fatigue() => memories.GetFirstMemoryOfDef(PMC_DefOf.PMC_RationFatigue);

            Eat();
            Check(Fatigue()?.CurStageIndex == 0 && Fatigue().MoodOffset() == -1f, $"one ration: 'ate a ration' at -1 ({Fatigue()?.MoodOffset()})");
            for (int i = 0; i < 9; i++) Eat();
            int count = memories.Memories.Count(m => m.def == PMC_DefOf.PMC_RationFatigue);
            Check(count == 1 && Fatigue().MoodOffset() == -8f, $"ten rations: one memory, capped at -8 ({count}, {Fatigue()?.MoodOffset()})");
            Thought_Memory fatigue = Fatigue();
            fatigue.age = fatigue.DurationTicks;
            fatigue.ThoughtInterval();
            Check(fatigue.CurStageIndex == 6 && !fatigue.ShouldDiscard, $"a day without rations eases it one stage (stage {fatigue.CurStageIndex})");
            fatigue.SetForcedStage(0);
            fatigue.age = fatigue.DurationTicks;
            fatigue.ThoughtInterval();
            Check(fatigue.ShouldDiscard, "the last stage expires");
            memories.RemoveMemoriesOfDef(PMC_DefOf.PMC_RationFatigue);
        }

        private static void RunNutrientBases(Pawn eater)
        {
            ThingDef protein = PMC_DefOf.PMC_ProteinBase, vegetable = PMC_DefOf.PMC_VegetableBase;
            RecipeDef fine = DefDatabase<RecipeDef>.GetNamed("CookMealFine");
            Check(fine.ingredients[0].filter.Allows(protein) && fine.ingredients[1].filter.Allows(vegetable),
                "a fine meal takes protein base as protein and vegetable base as plant food");
            Check(DefDatabase<RecipeDef>.GetNamed("CookMealSimple").fixedIngredientFilter.Allows(protein), "cooking recipes accept the bases");
            Check(Building_NutrientPasteDispenser.IsAcceptableFeedstock(protein) && Building_NutrientPasteDispenser.IsAcceptableFeedstock(vegetable)
                && ThingDefOf.Hopper.building.fixedStorageSettings.filter.Allows(protein) && ThingDefOf.Hopper.building.fixedStorageSettings.filter.Allows(vegetable),
                "hoppers and the paste dispenser take the bases");
            Check(FoodUtility.GetFoodKind(protein) != FoodKind.Meat, "protein base is not meat for vegetarians");
            Check(protein.GetCompProperties<CompProperties_Rottable>()?.daysToRotStart > 30 && vegetable.GetCompProperties<CompProperties_Rottable>()?.daysToRotStart > 30,
                "the bases keep longer than vanilla raw food");

            if (eater.story.traits.HasTrait(TraitDefOf.Ascetic))
            {
                Skip("nutrient base thoughts (the eater is ascetic)");
                return;
            }
            bool Gives(Thing food, ThoughtDef thought) => FoodUtility.ThoughtsFromIngesting(eater, food, food.def).Any(t => t.thought == thought);
            Thing MealWith(ThingDef mealDef, ThingDef ingredient)
            {
                Thing meal = ThingMaker.MakeThing(mealDef);
                meal.TryGetComp<CompIngredients>().RegisterIngredient(ingredient);
                return meal;
            }
            if (!ThoughtUtility.ThoughtNullified(eater, ThoughtDefOf.AteRawFood))
                Check(Gives(ThingMaker.MakeThing(protein), ThoughtDefOf.AteRawFood), "eating a base raw gives 'ate raw food'");
            Check(Gives(MealWith(ThingDefOf.MealSimple, vegetable), PMC_DefOf.PMC_AteNutrientBase), "a cooked meal with a base gives 'company stock in the meal'");
            Check(!Gives(MealWith(ThingDefOf.MealNutrientPaste, protein), PMC_DefOf.PMC_AteNutrientBase), "nutrient paste made from a base gives no stock memory");
            Thing both = MealWith(ThingDefOf.MealSimple, protein);
            both.TryGetComp<CompIngredients>().RegisterIngredient(vegetable);
            int stockThoughts = FoodUtility.ThoughtsFromIngesting(eater, both, both.def).Count(t => t.thought == PMC_DefOf.PMC_AteNutrientBase);
            Check(stockThoughts == 1, $"a meal with both bases counts the stock memory once ({stockThoughts})");
            // Vanilla scores raw food like a simple meal for an eater whose genes don't mind raw food, so for them the
            // stock memory alone tips the balance to raw. The comparison only holds for everyone else.
            if (eater.genes != null && eater.genes.DontMindRawFood)
            {
                Skip("meal vs raw base (the eater's genes don't mind raw food)");
                return;
            }
            Thing raw = ThingMaker.MakeThing(protein);
            float mealScore = FoodUtility.FoodOptimality(eater, both, both.def, 0f), rawScore = FoodUtility.FoodOptimality(eater, raw, raw.def, 0f);
            Check(mealScore > rawScore + 20f, $"a meal cooked from both bases beats eating a base raw ({mealScore:0} vs {rawScore:0})");
        }

        private static void RunFortunes(Pawn officer, Map map)
        {
            PMCGameComponent comp = PMCGameComponent.Instance;

            // ---- lost supply drop ----
            IncidentDef lostDef = PMC_DefOf.PMC_SupplyDropLost;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(lostDef.category, map);
            Check(!comp.NextDropLost && CanFireFresh(lostDef, parms), "a supply drop can be lost while signed with a drop point");
            Check(lostDef.Worker.TryExecute(parms) && comp.NextDropLost, "the lost-drop incident marks the next drop lost");
            Check(!CanFireFresh(lostDef, StorytellerUtility.DefaultParmsNow(lostDef.category, map)), "only one drop is lost at a time");
            // Make a shortfall so a real drop would deliver something.
            Thing issuedFood = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_ProteinBase).FirstOrDefault(CompIssued.IsIssued);
            issuedFood?.Destroy();
            int skipped = comp.RunScheduledDrop(instant: true);
            Check(skipped == 0 && !comp.NextDropLost && comp.TicksUntilSupply > 0, "the lost drop is skipped and the next one scheduled");
            int madeUp = comp.RunScheduledDrop(instant: true);
            Check(issuedFood == null || madeUp > 0, $"the drop after makes up the shortfall ({madeUp} items)");

            // ---- quartermaster called away ----
            IncidentDef awayDef = PMC_DefOf.PMC_QuartermasterAway;
            parms = StorytellerUtility.DefaultParmsNow(awayDef.category, map);
            Check(Quartermaster.ShipOver(map) != null && CanFireFresh(awayDef, parms), "the quartermaster can be called away while in orbit");
            Check(awayDef.Worker.TryExecute(parms) && comp.QuartermasterAway && Quartermaster.ShipOver(map) == null, "calling it away clears it from orbit");
            Quartermaster.EnsureAll();
            Check(Quartermaster.ShipOver(map) == null, "it stays away while the absence lasts");
            comp.EndQuartermasterAbsenceForTest();
            Quartermaster.EnsureAll();
            QuartermasterShip back = Quartermaster.ShipOver(map);
            Check(back != null && Scrip.CountIn(back.Goods) > 0 && !comp.TakeQuartermasterReturn(), "it comes back restocked when the absence ends");
            qmRestockTick = back?.NextRestockTick ?? -1;

            // ---- bad intel ----
            float basePoints = StorytellerUtility.DefaultThreatPointsNow(map);
            ContractGen.ForceBadIntel = true;
            try
            {
                Quest fob = Contracts.Generate(PMC_DefOf.PMC_DefendFOB);
                if (fob != null)
                {
                    float predicted = basePoints * ContractTuning.For(PMC_DefOf.PMC_DefendFOB).pointsFactor.max;
                    List<float> waves = fob.PartsListForReading.OfType<QuestPart_Incident>().Select(IncidentPoints).ToList();
                    Check(HasBadIntelLetter(fob) && waves.Count > 0 && waves.All(p => p > predicted),
                        $"bad intel: every FOB wave outweighs the briefing ({waves.Select(p => p.ToString("0")).ToCommaList()} vs {predicted:0})");
                    fob.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
                }
                Quest hold = Contracts.Generate(PMC_DefOf.PMC_HoldPosition);
                if (hold != null)
                {
                    float predicted = basePoints * ContractTuning.For(PMC_DefOf.PMC_HoldPosition).pointsFactor.max;
                    List<float> extra = hold.PartsListForReading.OfType<QuestPart_Incident>().Select(IncidentPoints).ToList();
                    Check(HasBadIntelLetter(hold) && extra.Count == 1 && extra[0] > predicted,
                        $"bad intel: an unreported force hits the position ({extra.FirstOrDefault():0} vs {predicted:0})");
                    hold.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
                }
                Quest patrol = Contracts.Generate(PMC_DefOf.PMC_Patrol);
                if (patrol != null)
                {
                    float predicted = basePoints * ContractTuning.For(PMC_DefOf.PMC_Patrol).pointsFactor.max;
                    List<SitePart> threatParts = patrol.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>()
                        .SelectMany(s => s.parts).Where(p => p.def.wantsThreatPoints).ToList();
                    // Vanilla's ambush worker scales its points by 0.8 (SitePartWorker_Ambush); the other threat workers only
                    // raise points to a minimum. So compare each part with the briefed maximum as that worker would set it.
                    float Briefed(SitePart p) => predicted * (p.def.Worker is SitePartWorker_Ambush ? 0.8f : 1f);
                    Check(HasBadIntelLetter(patrol) && threatParts.Any(p => p.parms.threatPoints >= Briefed(p)),
                        $"bad intel: one patrol threat is heavier than briefed ({threatParts.Select(p => $"{p.def.defName} {p.parms.threatPoints:0} vs {Briefed(p):0}").ToCommaList()})");
                    patrol.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
                }
            }
            finally
            {
                ContractGen.ForceBadIntel = false;
            }
            Quest briefed = Contracts.Generate(PMC_DefOf.PMC_DefendFOB);
            if (briefed != null)
            {
                Check(!HasBadIntelLetter(briefed), "good intel: no intel-failure letter");
                briefed.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
            }
        }

        /// <summary>
        /// CanFireNow caches its answer per tick, and the whole test runs in one tick (the storyteller may already
        /// have asked, before the colony was set up), so clear the cache first.
        /// </summary>
        private static bool CanFireFresh(IncidentDef def, IncidentParms parms)
        {
            HarmonyLib.AccessTools.FieldRefAccess<IncidentWorker, int>("lastCheckCanRunTick")(def.Worker) = -1;
            return def.Worker.CanFireNow(parms);
        }

        private static float IncidentPoints(QuestPart_Incident part) =>
            HarmonyLib.AccessTools.FieldRefAccess<QuestPart_Incident, IncidentParms>("incidentParms")(part)?.points ?? 0f;

        private static bool HasBadIntelLetter(Quest quest) =>
            quest.PartsListForReading.OfType<QuestPart_Letter>().Any(l => l.letter != null && l.letter.Label.ToString() == "PMC_BadIntelLabel".Translate().ToString());

        /// <summary>
        /// Expects a fresh unsigned game (quicktest runs a non-PMC scenario). Checks HQ stays dormant, then signs
        /// through HQ's offer quest. Leaves the colony signed, standing at 100, with the founding delivery cancelled
        /// so its officer doesn't skew the capacity checks that follow.
        /// </summary>
        private static void RunServiceContract(Faction pmc)
        {
            Faction player = Faction.OfPlayer;
            PMCGameComponent comp = PMCGameComponent.Instance;
            ServiceContract contract = comp.Contract;
            CommandState command = comp.Command;
            Map map = Find.AnyPlayerHomeMap;

            // ---- dormant before signing ----
            Check(!ServiceContract.Signed && contract.Determined, "a non-PMC game starts unsigned");
            Check(pmc.RelationKindWith(player) == FactionRelationKind.Neutral && !pmc.allowRoyalFavorRewards,
                $"unsigned company is neutral and pays no Performance ({pmc.RelationKindWith(player)}, {pmc.GoodwillWith(player)})");
            Pawn negotiator = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => !(p.skills?.GetSkill(SkillDefOf.Social)?.TotallyDisabled ?? true));
            HarmonyLib.AccessTools.Method(typeof(PMCGameComponent), "Sweep").Invoke(comp, null);
            Check(command.ReplacementDueTick == CommandState.NotScheduled && command.PendingReplacement == null,
                "unsigned: HQ schedules no replacement officer");
            Check(map.mapPawns.FreeColonistsSpawned.All(p => p.foodRestriction == null || p.foodRestriction.CurrentFoodPolicy != comp.FollowerFoodPolicy()),
                "unsigned: colonists keep their food policies");
            List<Faction> companies = PMCFaction.All.ToList();
            Check(companies.Count >= 2 && companies.All(c => c != pmc ? c.HostileTo(pmc) : true) && companies.All(c => !c.HostileTo(player)),
                $"unsigned: {companies.Count} companies, hostile to each other, none hostile to the colony");
            Check(Faction.OfEmpire == null || companies.All(c => c.RelationKindWith(Faction.OfEmpire) == FactionRelationKind.Neutral),
                "companies start neutral to the Empire");
            Check(Faction.OfEmpire == null || !RivalRelations.EnemiesOf(pmc).Contains(Faction.OfEmpire), "signing wouldn't make the Empire an enemy");
            int goodwillBefore = pmc.BaseGoodwillWith(player);
            Standing.Penalize(5, null);
            Check(pmc.BaseGoodwillWith(player) == goodwillBefore, "unsigned: HQ penalties do nothing");

            // ---- comms console ----
            if (negotiator != null)
            {
                DiaNode root = FactionDialogMaker.FactionDialogFor(negotiator, pmc);
                DiaOption sign = root.options.FirstOrDefault(o => OptionText(o) == "PMC_SignContract".Translate());
                Check(sign != null && !sign.disabled && root.options.IndexOf(sign) == root.options.Count - 2,
                    "comms console offers to sign, before Disconnect");
            }
            FactionRelation there = pmc.RelationWith(player), back = player.RelationWith(pmc);
            there.kind = back.kind = FactionRelationKind.Hostile;
            Check(!ServiceContract.CanSign(pmc).Accepted, "a hostile company won't sign");
            there.kind = back.kind = FactionRelationKind.Neutral;

            // ---- HQ's offer ----
            contract.Update(Find.TickManager.TicksGame);
            Check(contract.OfferDueTick != ServiceContract.NotScheduled, "unsigned: HQ schedules its offer");
            Quest offer = contract.Offer(pmc);
            Check(offer != null && offer.State == QuestState.NotYetAccepted, $"HQ offers a service contract ({offer?.State})");
            if (offer == null || negotiator == null)
                return;
            AcceptQuest(offer, negotiator);
            Check(ServiceContract.Signed && offer.State == QuestState.EndedSuccess, $"accepting the offer signs the contract ({offer.State})");
            Check(pmc.RelationKindWith(player) == FactionRelationKind.Ally && pmc.GoodwillWith(player) == 100 && pmc.allowRoyalFavorRewards,
                "signing pins the company as an ally at 100");
            DiaNode after = FactionDialogMaker.FactionDialogFor(negotiator, pmc);
            Check(!after.options.Any(o => OptionText(o) == "PMC_SignContract".Translate()), "signed: comms console no longer offers to sign");

            // ---- the founding delivery ----
            Quest founding = command.PendingReplacement;
            Pawn founder = founding?.PartsListForReading.OfType<QuestPart_JoinPlayer>().FirstOrDefault()?.pawns.FirstOrDefault();
            // Once the quest starts, the setup part moves its pawns and items into the shuttle.
            List<Thing> cargo = founding?.PartsListForReading.OfType<RimWorld.QuestGen.QuestPart_SetupTransportShip>().FirstOrDefault()
                ?.transportShip?.TransporterComp?.innerContainer.ToList();
            Check(founding?.root == PMC_DefOf.PMC_FoundingOfficer && founding.State == QuestState.Ongoing, $"signing sends the founding officer ({founding?.root?.defName}, {founding?.State})");
            Check(founder != null && Membership.RankOf(founder) == PMC_DefOf.PMC_SecondLieutenant, "the founding officer is a second lieutenant");
            Check(cargo != null && cargo.Any(t => t.GetInnerIfMinified().def == PMC_DefOf.PMC_Flagpole) && !cargo.Any(t => t.GetInnerIfMinified().def.defName == "PMC_SupplyBeacon"),
                $"the founding shuttle carries the colors and no old supply beacon ({cargo?.Count ?? 0} cargo items)");
            Check(founder != null && founder.Faction == player && cargo != null && cargo.Contains(founder), "the founding officer joins and rides the shuttle");

            founding?.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
            if (founder != null && !founder.Destroyed)
                founder.Destroy();
            Standing.Set(100);
        }

        /// <summary>
        /// Rival companies: colors, mutual hostility, the inherited enemies, the lock on rival goodwill, contracts
        /// aimed at rivals, and company uniforms. Expects the colony freshly signed with <paramref name="employer"/>.
        /// </summary>
        private static void RunRivals(Faction employer)
        {
            Faction player = Faction.OfPlayer;
            List<Faction> companies = PMCFaction.All.ToList();
            Faction rival = companies.FirstOrDefault(f => f != employer);
            Check(rival != null, $"the planet has a rival company ({companies.Count} companies)");
            if (rival == null)
                return;
            employerId = employer.loadID;
            rivalId = rival.loadID;
            Check(ServiceContract.Current.Employer == employer && PMCFaction.Faction == employer && PMCFaction.IsEmployer(employer)
                && PMCFaction.IsRival(rival) && !PMCFaction.IsRival(employer), "the signed company is the employer; the other is a rival");

            // ---- colors ----
            List<UnityEngine.Color> palette = CompanyColors.Palette;
            Check(palette?.Count == 5 && companies.All(c => c.color != null && palette.Any(p => p.IndistinguishableFrom(c.color.Value))),
                "every company has a palette color");
            bool distinct = true;
            for (int i = 0; i < companies.Count; i++)
                for (int j = i + 1; j < companies.Count; j++)
                    distinct &= !companies[i].Color.IndistinguishableFrom(companies[j].Color);
            Check(distinct, "every company's color is different");
            Check(SupplyDrops.UniformColor.IndistinguishableFrom(employer.Color), "issued uniforms take the employer's color");
            Pawn trooper = PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed("PMC_Contractor"), rival));
            List<Apparel> dyeable = trooper.apparel.WornApparel.Where(a => a.TryGetComp<CompColorable>() != null).ToList();
            Check(dyeable.Count > 0 && dyeable.All(a => a.DrawColor.IndistinguishableFrom(rival.Color)),
                $"a rival contractor wears the rival's color ({dyeable.Count} dyeable items)");
            Find.WorldPawns.PassToWorld(trooper, PawnDiscardDecideMode.Discard);

            // ---- relations ----
            bool mutual = true;
            for (int i = 0; i < companies.Count; i++)
                for (int j = i + 1; j < companies.Count; j++)
                    mutual &= companies[i].HostileTo(companies[j]);
            Check(mutual, "companies are hostile to each other");
            Check(rival.HostileTo(player) && rival.GoodwillWith(player) == RivalRelations.RivalGoodwill && !rival.allowRoyalFavorRewards,
                $"signing made the rival the colony's enemy ({rival.RelationKindWith(player)} at {rival.GoodwillWith(player)})");
            rival.TryAffectGoodwillWith(player, 50, canSendMessage: false, canSendHostilityLetter: false);
            Check(rival.HostileTo(player) && rival.GoodwillWith(player) == RivalRelations.RivalGoodwill,
                $"goodwill with a rival stays capped while under contract ({rival.GoodwillWith(player)})");
            FactionRelation there = rival.RelationWith(player), back = player.RelationWith(rival);
            there.kind = back.kind = FactionRelationKind.Neutral;
            there.baseGoodwill = back.baseGoodwill = 0;
            RivalRelations.EnforceLocked();
            Check(rival.HostileTo(player) && rival.BaseGoodwillWith(player) == RivalRelations.RivalGoodwill, "the sweep restores a rival's hostility");

            // ---- contracts aimed at rivals ----
            using (ContractTarget.Force(rival))
            {
                Check(ContractGen.TryFindEnemy(out Faction enemy) && enemy == rival, "a rival-targeted contract fights the rival");
                List<SitePartDef> camp = SiteMakerHelper.SitePartDefsWithTag("BanditCamp").Take(1).ToList();
                Check(SiteMakerHelper.TryFindRandomFactionFor(camp, out Faction campOwner) && campOwner == rival, $"a rival-targeted camp belongs to the rival ({campOwner?.Name})");
            }
            Check(ContractTarget.Target == null, "the rival target is cleared after generation");
            Quest fob = Contracts.Generate(PMC_DefOf.PMC_DefendFOB, rival: rival);
            // The waves sit in delayed incident parts, which Quest.InvolvedFactions doesn't list.
            List<Faction> raiders = fob?.PartsListForReading.OfType<QuestPart_Incident>()
                .Select(p => HarmonyLib.Traverse.Create(p).Field("incidentParms").GetValue<IncidentParms>()?.faction).ToList();
            Check(raiders != null && raiders.Count > 0 && raiders.All(f => f == rival), $"a rival-targeted Defend the FOB sends the rival ({raiders?.Count ?? 0} waves)");
            fob?.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
            int rolls = 0, aimed = 0;
            for (; rolls < 400; rolls++)
            {
                using (ContractTarget.Roll())
                    aimed += ContractTarget.Target != null ? 1 : 0;
            }
            float share = aimed / (float)rolls;
            Check(share > 0.65f && share < 0.85f, $"about 3 in 4 contracts are aimed at a rival ({share:P0})");
        }

        /// <summary>
        /// Company scrip and the quartermaster ship. Expects the colony signed. Briefly unsigns to see the ship
        /// recalled, then re-signs with the same employer; leaves standing as it found it and the ship in orbit.
        /// </summary>
        private static void RunScrip(Pawn negotiator, Map map)
        {
            Faction pmc = PMCFaction.Faction;
            ThingDef scrip = Scrip.Def;

            // ---- the item ----
            Check(scrip.stackLimit == 2000 && UnityEngine.Mathf.Approximately(scrip.BaseMarketValue, 1f),
                $"scrip stacks to {scrip.stackLimit} and is worth 1 silver ({scrip.BaseMarketValue})");
            // Vanilla's stack-count rule with 4 images: 1 / 2-999 / 1,000-1,999 / a full stack.
            string ScripTex(int count) => (scrip.graphic as Graphic_StackCount)?.SubGraphicForStackCount(count, scrip).MatSingle.mainTexture?.name;
            Check(ScripTex(1) == "Scrip_a" && ScripTex(500) == "Scrip_b" && ScripTex(1500) == "Scrip_c" && ScripTex(scrip.stackLimit) == "Scrip_d",
                $"scrip shows a bigger pile as the stack grows ({ScripTex(1)}, {ScripTex(500)}, {ScripTex(1500)}, {ScripTex(scrip.stackLimit)})");
            Check(PMC_DefOf.PMC_Quartermaster.WillTrade(scrip) && !DefDatabase<TraderKindDef>.GetNamed("Orbital_CombatSupplier").WillTrade(scrip)
                && !PMCFaction.Faction.def.caravanTraderKinds.Any(k => k.WillTrade(scrip)),
                "only the quartermaster takes scrip outside a scrip trade");

            // ---- issued gear is company property: no trader buys it back ----
            Quartermaster.EnsureAll();
            ITrader qmShip = Quartermaster.ShipOver(map);
            if (qmShip == null)
            {
                Skip("issued gear stays unsold (no quartermaster in orbit)");
            }
            else
            {
                ThingDef rifleDef = DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle");
                Thing issuedRifle = ThingMaker.MakeThing(rifleDef);
                CompIssued.MarkIssued(issuedRifle);
                Thing ownRifle = ThingMaker.MakeThing(rifleDef);
                Check(CompIssued.IsIssued(issuedRifle) && !TradeUtility.PlayerSellableNow(issuedRifle, qmShip) && TradeUtility.PlayerSellableNow(ownRifle, qmShip),
                    "traders won't buy issued gear, but buy the unit's own");
                issuedRifle.Destroy();
                ownRifle.Destroy();
            }

            // ---- rewards ----
            var items = new Reward_Items();
            items.items.Add(ThingMaker.MakeThing(ThingDefOf.ComponentIndustrial));
            Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel);
            steel.stackCount = 75;
            items.items.Add(steel);
            float value = items.TotalMarketValue;
            var goodwill = new Reward_Goodwill { faction = pmc, amount = 5 };
            var rewards = new List<Reward> { items, goodwill };
            int paid = Scrip.Convert(rewards);
            List<Thing> scripItems = rewards.OfType<Reward_Items>().SelectMany(r => r.items).ToList();
            Check(rewards.Contains(goodwill) && rewards.OfType<Reward_Items>().Count() == 1 && scripItems.All(t => t.def == scrip)
                && UnityEngine.Mathf.Abs(Scrip.CountIn(scripItems) - value) <= 1f && paid == Scrip.CountIn(scripItems),
                $"item rewards become scrip of the same value ({paid} scrip for {value:0} silver), goodwill kept");
            List<Thing> payout = Scrip.MakeStacks(5 * scrip.stackLimit + 1);
            Check(payout.Count == 6 && Scrip.CountIn(payout) == 5 * scrip.stackLimit + 1 && payout.Take(5).All(t => t.stackCount == scrip.stackLimit),
                $"large scrip payouts split into full stacks ({payout.Count} stacks for {5 * scrip.stackLimit + 1})");
            Quest fob = Contracts.Generate(PMC_DefOf.PMC_DefendFOB);
            List<Thing> fobItems = fob?.PartsListForReading.OfType<QuestPart_Choice>().SelectMany(c => c.choices)
                .SelectMany(o => o.rewards.OfType<Reward_Items>()).SelectMany(r => r.items).ToList();
            Check(fobItems != null && fobItems.Count > 0 && fobItems.All(t => t.def == scrip),
                $"a contract pays scrip, not items ({fobItems?.Select(t => t.def.defName).Distinct().ToCommaList() ?? "no quest"})");
            fob?.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);

            // ---- the ship ----
            Quartermaster.EnsureAll();
            Quartermaster.EnsureAll();
            List<QuartermasterShip> ships = map.passingShipManager.passingShips.OfType<QuartermasterShip>().ToList();
            QuartermasterShip ship = ships.FirstOrDefault();
            Check(ships.Count == 1 && ship.Faction == pmc && ship.CanTradeNow, $"one quartermaster in orbit, from the employer ({ships.Count})");
            if (ship == null)
                return;
            List<Thing> stock = ship.Goods.ToList();
            var stores = new List<ThingDef> { ThingDefOf.Steel, ThingDefOf.ComponentIndustrial, ThingDefOf.MedicineIndustrial, ThingDefOf.Chemfuel, ThingDefOf.Cloth, ThingDefOf.GoJuice };
            ThingDef parka = DefDatabase<ThingDef>.GetNamed("Apparel_Parka");
            List<ThingDef> wares = stock.Where(t => t.def != scrip && t.def != PMC_DefOf.PMC_Ration && t.def != parka && !(t is Genepack) && !stores.Contains(t.def)).Select(t => t.GetInnerIfMinified().def).ToList();
            Check(stock.Any(t => t.def == PMC_DefOf.PMC_Ration), "the quartermaster sells rations");
            List<Thing> parkas = stock.Where(t => t.def == parka).ToList();
            Check(parkas.Count > 0 && parkas.All(t => t.DrawColor.IndistinguishableFrom(SupplyDrops.UniformColor) && !CompIssued.IsIssued(t))
                && PMC_DefOf.PMC_Quartermaster.WillTrade(parka), $"it deals in parkas in the company color, not issued ({parkas.Count})");
            Check(Scrip.CountIn(stock) >= 4000 && !stock.Any(t => t.def == ThingDefOf.Silver), $"the quartermaster holds a scrip float and no silver ({Scrip.CountIn(stock)})");
            Check(wares.Count > 0 && wares.All(d => StockGenerator_TechBand.EffectiveTechLevel(d) >= TechLevel.Industrial && StockGenerator_TechBand.EffectiveTechLevel(d) <= TechLevel.Spacer),
                $"its kit is all industrial to spacer ({wares.Count} lines)");
            Check(wares.Any(d => d.IsRangedWeapon) && wares.Any(d => d.IsApparel), "it stocks guns and armor");
            var specialists = new List<string> { "Gun_SniperRifle" };
            if (Entitlement.CombatExtendedActive)
                specialists.AddRange(new[] { "CE_DisposableRocketLauncher", "Ammo_762x51mmNATO_FMJ", "Ammo_762x51mmNATO_AP" });
            List<string> absent = specialists.Where(n => !stock.Any(t => t.def.defName == n)).ToList();
            Check(absent.Count == 0, $"it always stocks long-range and anti-armor weapons with their ammo (not stocked: {string.Join(", ", absent)})");
            Check(specialists.All(n => PMC_DefOf.PMC_Quartermaster.WillTrade(DefDatabase<ThingDef>.GetNamed(n))), "it buys its long-range and anti-armor stock back");
            Check(wares.Where(d => d.IsWeapon).All(d => StockGenerator_TechBand.EffectiveTechLevel(d) <= TechLevel.Industrial) && !PMC_DefOf.PMC_Quartermaster.WillTrade(DefDatabase<ThingDef>.GetNamed("Gun_ChargeRifle")),
                "its weapons stop at industrial");
            List<Thing> turrets = stock.Where(t => t.GetInnerIfMinified().def.building?.IsTurret == true).ToList();
            Check(turrets.All(t => t is MinifiedThing), $"its turrets come packed ({turrets.Count})");
            List<ThingDef> missing = stores.Where(d => !stock.Any(t => t.def == d)).ToList();
            Check(missing.Count == 0, $"it sells steel, components, medicine, chemfuel, cloth and go-juice (not stocked: {string.Join(", ", missing.Select(d => d.defName))})");
            if (ModsConfig.BiotechActive)
            {
                List<GeneDef> hussarGenes = DefDatabase<XenotypeDef>.GetNamed("Hussar").genes;
                List<Genepack> packs = stock.OfType<Genepack>().ToList();
                Check(packs.Count == 1 && packs[0].GeneSet.GenesListForReading.Count == hussarGenes.Count && hussarGenes.All(packs[0].GeneSet.GenesListForReading.Contains)
                    && PMC_DefOf.PMC_Quartermaster.WillTrade(ThingDefOf.Genepack),
                    $"Biotech: it sells one genepack with every hussar gene and buys genepacks ({packs.Count}: {packs.FirstOrDefault()?.LabelNoCount})");
            }
            Check(PMC_DefOf.PMC_Quartermaster.WillTrade(DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle")) && PMC_DefOf.PMC_Quartermaster.WillTrade(ThingDefOf.Steel)
                && !PMC_DefOf.PMC_Quartermaster.WillTrade(ThingDefOf.Gold), "it buys rifles and field stores but not gold");
            if (Entitlement.CombatExtendedActive)
                Check(DefDatabase<ThingDef>.AllDefs.Any(d => d.tradeTags?.Contains("CE_Ammo") == true && d.tradeability.TraderCanSell() && PMC_DefOf.PMC_Quartermaster.WillTrade(d)),
                    "CE: the quartermaster deals in ammo");

            ship.Depart();
            Check(Quartermaster.ShipOver(map) == ship, "the quartermaster ignores calls to depart");
            int ticks = Find.TickManager.TicksGame;
            Check(ship.NextRestockTick > ticks && ship.NextRestockTick <= ticks + QuartermasterShip.RestockIntervalTicks, "the quartermaster schedules a restock");

            // ---- trading ----
            if (negotiator != null)
            {
                TradeSession.SetupWith(ship, negotiator, giftMode: false);
                try
                {
                    TradeDeal deal = TradeSession.deal;
                    Check(ScripTrade.Active && deal.CurrencyTradeable?.ThingDef == scrip && deal.CurrencyTradeable.CountHeldBy(Transactor.Trader) == Scrip.CountIn(ship.Goods),
                        "trading with the quartermaster uses scrip as the currency");
                    Check(!deal.AllTradeables.Any(t => t.HasAnyThing && t.ThingDef == ThingDefOf.Silver) && deal.AllTradeables.Count(t => t.IsCurrency) == 1,
                        "silver is no money there");
                }
                finally
                {
                    TradeSession.Close();
                }
                Check(!ScripTrade.Active, "closing the trade ends the scrip session");
            }
            Thing coins = ThingMaker.MakeThing(ThingDefOf.Silver);
            coins.stackCount = 300;
            int before = Scrip.CountIn(ship.Goods);
            ship.GetDirectlyHeldThings().TryAdd(coins, canMergeWithExistingStacks: false);
            int converted = ScripTrade.ConvertTraderSilver(ship);
            Check(converted == 300 && !ship.Goods.Any(t => t.def == ThingDefOf.Silver) && Scrip.CountIn(ship.Goods) == before + 300,
                "an employer trader's silver becomes scrip as a trade opens");

            // ---- contract ends ----
            int standing = Standing.Value;
            ServiceContract.Current.ResetForTest();
            Quartermaster.EnsureAll();
            Check(Quartermaster.ShipOver(map) == null, "unsigned: the quartermaster leaves");
            Check(!ScripTrade.UsesScrip(ship), "unsigned: the company trades in silver again");
            ServiceContract.Sign(map, pmc, sendFoundingOfficer: false);
            Standing.Set(standing);
            Quartermaster.EnsureAll();
            Check(ServiceContract.Signed && Quartermaster.ShipOver(map)?.Faction == pmc, "re-signed: a new quartermaster arrives");
            qmRestockTick = Quartermaster.ShipOver(map)?.NextRestockTick ?? -1;
        }

        /// <summary>
        /// Generates our contracts and drives them through their signals (no raid actually arrives). Leaves standing
        /// as it found it; the members gain some Performance.
        /// </summary>
        private static void RunContracts(Pawn officer, Pawn soldier, Pawn follower, Map map)
        {
            Faction pmc = PMCFaction.Faction;
            int standing = Standing.Value;

            // ---- the Performance split ----
            List<Pawn> participants = QuestPart_PMCSplitPerformance.Participants(map);
            Check(participants.Contains(officer) && participants.Contains(soldier) && !participants.Contains(follower),
                $"contract pay goes to members only ({participants.Count} on the map)");
            int officerFavor = officer.royalty.GetFavor(pmc), followerFavor = follower.royalty.GetFavor(pmc);
            Dictionary<Pawn, int> paid = QuestPart_PMCSplitPerformance.Pay(map, 7);
            int share = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.CeilToInt(7f / participants.Count));
            Check(paid.Count == participants.Count && paid.Values.All(v => v == share) && officer.royalty.GetFavor(pmc) == officerFavor + share
                && follower.royalty.GetFavor(pmc) == followerFavor, $"a pool of 7 is split evenly, rounded up ({share} each)");

            // ---- Defend the FOB ----
            Quest fob = Contracts.Generate(PMC_DefOf.PMC_DefendFOB);
            Check(fob != null, "Defend the FOB can be offered");
            if (fob != null)
            {
                var split = fob.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().FirstOrDefault();
                var waves = fob.PartsListForReading.OfType<QuestPart_Incident>().ToList();
                var allDefeated = fob.PartsListForReading.OfType<QuestPart_PassAll>().FirstOrDefault();
                Check(fob.InvolvedFactions.Contains(pmc), "FOB contract comes from the company");
                Check(split != null && split.pool > 0 && split.mapParent == map.Parent, $"FOB pays a Performance pool on the home map ({split?.pool})");
                Check(waves.Count >= 1 && waves.Count <= 3 && allDefeated?.inSignals.Count == waves.Count, $"FOB schedules 1-3 waves and waits for all of them ({waves.Count})");
                Check(fob.PartsListForReading.OfType<QuestPart_Choice>().Any(c => c.choices.Count > 0 && c.choices.All(o => o.rewards.OfType<Reward_PMCPerformance>().Any())),
                    "every FOB reward option lists the Performance pool");
                Check(fob.PartsListForReading.OfType<QuestPart_PMCStandingPenalty>().Any(p => p.amount > 0), "losing the FOB costs standing");
                string text = fob.description.ToString();
                Check(!text.NullOrEmpty() && !text.Contains("ERR") && !text.Contains("["), "FOB description resolves");

                AcceptQuest(fob, officer);
                int pool = split?.pool ?? 0;
                int expect = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.CeilToInt(pool / (float)QuestPart_PMCSplitPerformance.Participants(map).Count));
                int before = officer.royalty.GetFavor(pmc);
                foreach (string signal in allDefeated?.inSignals ?? new List<string>())
                    Find.SignalManager.SendSignal(new Signal(signal));
                Check(fob.State == QuestState.EndedSuccess && officer.royalty.GetFavor(pmc) == before + expect,
                    $"defeating every wave wins the FOB contract and pays each member ({officer.royalty.GetFavor(pmc) - before} of {expect})");
            }

            // ---- Hold Position ----
            Quest hold = Contracts.Generate(PMC_DefOf.PMC_HoldPosition);
            Check(hold != null, "Hold Position can be offered");
            if (hold != null)
            {
                Site site = hold.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>().FirstOrDefault();
                Check(site != null && !site.Spawned && site.parts.Any(p => p.def == PMC_DefOf.PMC_HoldPositionSite), "Hold Position prepares a contested position, not yet on the map");
                Check(site != null && site.Faction != null && site.Faction.HostileTo(Faction.OfPlayer), $"the position belongs to an enemy, who raids it ({site?.Faction?.Name})");
                Check(hold.PartsListForReading.OfType<QuestPart_StartDetectionRaids>().Any() && hold.PartsListForReading.OfType<QuestPart_WorldObjectTimeout>().Any(),
                    "Hold Position has recurring raids and an arrival deadline");
                string text = hold.description.ToString();
                Check(!text.NullOrEmpty() && !text.Contains("ERR") && !text.Contains("["), "Hold Position description resolves");

                // Leaving early fails it and costs standing.
                AcceptQuest(hold, officer);
                Check(site != null && site.Spawned, "accepting puts the position on the world map");
                Standing.Set(100);
                string left = hold.PartsListForReading.OfType<QuestPart_PMCStandingPenalty>().Select(p => p.inSignal).FirstOrDefault(s => s.EndsWith("site.MapRemoved"));
                Find.SignalManager.SendSignal(new Signal(left ?? "none"));
                Check(hold.State == QuestState.EndedFailed && Standing.Value == 100 - ContractTuning.For(PMC_DefOf.PMC_HoldPosition).failPenalty,
                    $"leaving the position fails the contract and costs standing ({Standing.Value})");
                Check(site == null || !site.Spawned, "the position is removed when the contract ends");
            }

            Quest hold2 = Contracts.Generate(PMC_DefOf.PMC_HoldPosition);
            if (hold2 != null)
            {
                AcceptQuest(hold2, officer);
                string held = hold2.PartsListForReading.OfType<QuestPart_PMCStopSiteRaids>().FirstOrDefault()?.inSignal;
                Find.SignalManager.SendSignal(new Signal(held ?? "none"));
                Check(hold2.State == QuestState.EndedSuccess, "holding until relief wins the Hold Position contract");
            }


            // ---- Patrol ----
            Quest patrol = Contracts.Generate(PMC_DefOf.PMC_Patrol);
            Check(patrol != null, "Patrol can be offered");
            if (patrol != null)
            {
                List<WorldObject> waypoints = patrol.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject)
                    .Where(o => o is Site || o is PatrolCheckpoint).ToList();
                List<Site> threats = waypoints.OfType<Site>().ToList();
                var split = patrol.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().FirstOrDefault();
                Check(waypoints.Count >= 2 && waypoints.Count <= 3 && threats.All(s => s.parts.Any(p => p.def == PMC_DefOf.PMC_PatrolWaypoint) && s.parts.Count > 1),
                    $"Patrol lays out 2-3 waypoints, every site among them a threat ({waypoints.Count}, {threats.Count} threats)");
                Check(threats.Count > 0, "at least one waypoint holds a threat");
                Check(split != null && split.recordSignals.Count == waypoints.Count, "every waypoint sweep records who took part");
                string text = patrol.description.ToString();
                Check(!text.NullOrEmpty() && !text.Contains("ERR") && !text.Contains("["), "Patrol description resolves");
                Check(patrol.PartsListForReading.OfType<QuestPart_Delay>().Any(d => !(d is QuestPart_WorldObjectTimeout) && d.outSignalsCompleted != null && d.outSignalsCompleted.Any(s => s.EndsWith(".patrolTimeout")))
                    && !patrol.PartsListForReading.OfType<QuestPart_WorldObjectTimeout>().Any(d => !d.outSignalsCompleted.NullOrEmpty()),
                    "the Patrol's time limit is its own timer, not a waypoint's");
                Check(split != null && split.recordSignals.All(s => s.EndsWith("." + SitePartWorker_PMCPatrolWaypoint.SweptSignal)),
                    "every waypoint, threat or empty, is won by its Swept signal");

                AcceptQuest(patrol, officer);
                Check(waypoints.All(s => s.Spawned), "accepting puts the waypoints on the world map");
                int before = officer.royalty.GetFavor(pmc);
                int expect = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.CeilToInt((split?.pool ?? 0) / (float)QuestPart_PMCSplitPerformance.Participants(map).Count));
                // The first sweep is "made" from the home map so its members count as the patrol.
                List<string> sweeps = split?.recordSignals ?? new List<string>();
                for (int i = 0; i < sweeps.Count; i++)
                    Find.SignalManager.SendSignal(i == 0 ? new Signal(sweeps[i], new SignalArgs(map.Parent.Named("SUBJECT"))) : new Signal(sweeps[i]));
                Check(patrol.State == QuestState.EndedSuccess && officer.royalty.GetFavor(pmc) == before + expect && follower.royalty.GetFavor(pmc) == followerFavor,
                    $"sweeping every waypoint wins the Patrol and pays the members who swept ({officer.royalty.GetFavor(pmc) - before} of {expect})");
                Check(waypoints.All(s => !s.Spawned), "the waypoints are removed when the Patrol ends");
            }
            RunPatrolCheckpoint(officer, map);
            RunPatrolRepair(officer);

            // ---- Deployment ----
            Quest deployment = Contracts.Generate(PMC_DefOf.PMC_Deployment);
            Check(deployment != null, $"Deployment can be offered ({QuestNode_Root_PMCDeployment.Available(map).Count} members available)");
            if (deployment != null)
            {
                Thing shuttle = deployment.PartsListForReading.OfType<QuestPart_LendColonistsToFaction>().FirstOrDefault()?.shuttle;
                CompShuttle comp = shuttle?.TryGetComp<CompShuttle>();
                int asked = comp?.requiredColonistCount ?? 0;
                Check(comp != null && QuestNode_Root_PMCDeployment.IsDeploymentShuttle(shuttle), "Deployment sends a tagged company shuttle");
                Check(asked >= 1 && asked < QuestNode_Root_PMCDeployment.Available(map).Count, $"HQ asks for some members, never all ({asked})");
                Check(comp != null && comp.IsAllowed(soldier) && !comp.IsAllowed(follower), "only members may board the deployment shuttle");
                string text = deployment.description.ToString();
                Check(!text.NullOrEmpty() && !text.Contains("ERR") && !text.Contains("["), "Deployment description resolves");

                // Pretend the soldier went and came back.
                AcceptQuest(deployment, officer);
                QuestPart_LendColonistsToFaction lend = deployment.PartsListForReading.OfType<QuestPart_LendColonistsToFaction>().First();
                HarmonyLib.AccessTools.FieldRefAccess<QuestPart_LendColonistsToFaction, List<Thing>>("lentColonists")(lend).Add(soldier);
                var split = deployment.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().First();
                int soldierBefore = soldier.royalty.GetFavor(pmc), officerBefore = officer.royalty.GetFavor(pmc);
                Find.SignalManager.SendSignal(new Signal(split.inSignal));
                Check(deployment.State == QuestState.EndedSuccess && soldier.royalty.GetFavor(pmc) == soldierBefore + split.pool && officer.royalty.GetFavor(pmc) == officerBefore,
                    $"a returning detachment wins the Deployment and only the deployed are paid ({soldier.royalty.GetFavor(pmc) - soldierBefore} of {split.pool})");
            }

            // ---- operation order ----
            Quest operation = Contracts.Generate(PMC_DefOf.PMC_DefendFOB);
            if (operation != null)
            {
                PlanManager plans = PlanManager.Current;
                plans.ClearForTest();
                bool anyContract = OperationOrder.EligibleQuests().Any();
                Check(plans.CanDraft(PMC_DefOf.PMC_OperationOrder).Accepted == anyContract, $"an operation order needs an accepted contract (any now: {anyContract})");
                AcceptQuest(operation, officer);
                Check(OperationOrder.Eligible(operation) && OperationOrder.ContractMaps(operation).Contains(map.Parent),
                    "an accepted Defend the FOB contract is eligible, and its ground is the base");
                Check(plans.CanDraft(PMC_DefOf.PMC_OperationOrder, PlanTier.Basic, operation).Accepted, "an operation order can be drafted for it");
                plans.StartDraft(PMC_DefOf.PMC_OperationOrder, PlanTier.Basic, operation);
                Check(plans.Draft?.quest == operation, "the draft is bound to its contract");
                plans.CancelDraft();
                Plan order = plans.AddActiveForTest(PMC_DefOf.PMC_OperationOrder, PlanTier.Solid, operation);
                Check(!plans.CanDraft(PMC_DefOf.PMC_OperationOrder, PlanTier.Solid, operation).Accepted
                    && plans.CanDraft(PMC_DefOf.PMC_OperationOrder, PlanTier.Comprehensive, operation).Accepted,
                    "one operation order per contract, though it can be upgraded");
                plans.Upkeep();
                Check(PlanManager.Applies(order, officer) && officer.health.hediffSet.HasHediff(PMC_DefOf.PMC_OperationOrder.hediff)
                    && !follower.health.hediffSet.HasHediff(PMC_DefOf.PMC_OperationOrder.hediff), "the order reaches members on the contract's ground");
                Check(UnityEngine.Mathf.Approximately(order.def.BufferDays, 5f), "an operation order keeps a 5-day buffer");

                Quest elsewhere = Contracts.Generate(PMC_DefOf.PMC_HoldPosition);
                if (elsewhere != null)
                {
                    AcceptQuest(elsewhere, officer);
                    var remote = new Plan { def = PMC_DefOf.PMC_OperationOrder, quest = elsewhere };
                    Check(!PlanManager.Applies(remote, officer), "an order for a distant position does nothing at the base");
                    Check(plans.CanDraft(PMC_DefOf.PMC_OperationOrder, PlanTier.Basic, elsewhere).Accepted, "a second contract can have its own order");
                    elsewhere.End(QuestEndOutcome.Unknown, sendLetter: false);
                }

                operation.End(QuestEndOutcome.Unknown, sendLetter: false);
                plans.Upkeep();
                Check(plans.ActivePlan(PMC_DefOf.PMC_OperationOrder) == null && plans.SuspendedDraft == null,
                    "the order, and any set-aside draft for it, stands down when its contract ends");
                plans.ClearForTest();
            }
            // ---- the position itself ----
            int sandbags = map.listerThings.ThingsOfDef(ThingDefOf.Sandbags).Count;
            new GenStep_PMCPosition().Generate(map, default);
            int built = map.listerThings.ThingsOfDef(ThingDefOf.Sandbags).Count - sandbags;
            Check(built > 0, $"the position generator builds a sandbag ring ({built})");

            Standing.Set(standing);
        }

        /// <summary>
        /// Redeployment orders: issuing, ignoring, the transport choice, company shuttles, arrival and the shuttles'
        /// landing. Leaves one accepted order with shuttles on the way, for the save/load check.
        /// </summary>
        /// <summary>An empty patrol waypoint resolves on the world map: the caravan that reaches it sweeps it, no map is built.</summary>
        private static void RunPatrolCheckpoint(Pawn officer, Map map)
        {
            Quest patrol = null;
            PatrolCheckpoint checkpoint = null;
            for (int attempt = 0; attempt < 15 && checkpoint == null; attempt++)
            {
                patrol?.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
                patrol = Contracts.Generate(PMC_DefOf.PMC_Patrol);
                checkpoint = patrol?.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<PatrolCheckpoint>().FirstOrDefault();
            }
            if (checkpoint == null)
            {
                patrol?.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
                Skip("patrol checkpoint (15 patrols in a row had no empty waypoint)");
                return;
            }
            var split = patrol.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().FirstOrDefault();
            Check(split != null && split.recordSignals.Any(s => s.EndsWith("." + PatrolCheckpoint.SweptSignal)), "an empty waypoint is a checkpoint, swept by a caravan");
            AcceptQuest(patrol, officer);

            Pawn walker = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                mustBeCapableOfViolence: true, developmentalStages: DevelopmentalStage.Adult, canGeneratePawnRelations: false));
            if (Membership.CanEnlist(walker).Accepted)
                MembershipActions.Enlist(walker);
            bool enlisted = Membership.IsMember(walker);
            Caravan caravan = CaravanMaker.MakeCaravan(new[] { walker }, Faction.OfPlayer, checkpoint.Tile, addToWorldPawnsIfNotAlready: true);
            int maps = Find.Maps.Count;
            new CaravanArrivalAction_PMCSweepCheckpoint(checkpoint).Arrived(caravan);
            Check(!checkpoint.Spawned && Find.Maps.Count == maps, "a caravan reaching an empty waypoint sweeps it without building a map");
            if (enlisted)
                Check(split.Recorded.Contains(walker), "the members in the sweeping caravan take part in the patrol");
            else
                Skip("patrol checkpoint: the test pawn stayed a follower, so taking part is unchecked");

            if (enlisted)
                MembershipActions.DischargeDishonorable(walker);
            caravan.RemovePawn(walker);
            caravan.Destroy();
            // Leaving the caravan can already make the walker a world pawn; passing it again logs an error. Discard it either way.
            if (walker.IsWorldPawn())
                Find.WorldPawns.RemovePawn(walker);
            Find.WorldPawns.PassToWorld(walker, PawnDiscardDecideMode.Discard);
            patrol.End(QuestEndOutcome.Unknown, sendLetter: false);
        }

        /// <summary>A Patrol whose waypoints vanished without a sweep (older builds) is repaired and completes.</summary>
        private static void RunPatrolRepair(Pawn officer)
        {
            Quest patrol = Contracts.Generate(PMC_DefOf.PMC_Patrol);
            if (patrol == null)
            {
                Skip("patrol repair (no Patrol could be generated)");
                return;
            }
            AcceptQuest(patrol, officer);
            List<WorldObject> waypoints = patrol.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject)
                .Where(o => o is Site || o is PatrolCheckpoint).ToList();
            Check(PatrolWaypoints.RepairStalled() == 0 && patrol.State == QuestState.Ongoing, "the patrol repair leaves a healthy Patrol alone");
            foreach (WorldObject waypoint in waypoints)
            {
                if (!waypoint.Destroyed)
                    waypoint.Destroy();
            }
            int sent = PatrolWaypoints.RepairStalled();
            Check(patrol.State == QuestState.EndedSuccess && sent == waypoints.Count,
                $"a Patrol whose waypoints vanished unswept still completes ({patrol.State}, {sent} of {waypoints.Count} repaired)");
            if (patrol.State == QuestState.Ongoing)
                patrol.End(QuestEndOutcome.Unknown, sendLetter: false);
        }

        /// <summary>
        /// A threat waypoint on a real map: its ambush springs an hour in, the waypoint is swept once the enemies are
        /// dead, and until then leaving its map keeps the site on the world map.
        /// </summary>
        private static void RunPatrolWaypointMap()
        {
            Map home = Find.AnyPlayerHomeMap;
            SitePartDef ambush = DefDatabase<SitePartDef>.GetNamedSilentFail("AmbushEdge");
            Faction enemy = Find.FactionManager.RandomEnemyFaction(allowNonHumanlike: false);
            if (home == null || ambush == null || enemy == null || !TileFinder.TryFindNewSiteTile(out PlanetTile tile, home.Tile, 2, 10))
            {
                Skip("patrol waypoint map (no tile, enemy or ambush part)");
                return;
            }
            Site site = SiteMaker.MakeSite(new[] { PMC_DefOf.PMC_PatrolWaypoint, ambush }, tile, enemy, threatPoints: 300f);
            site.questTags = new List<string> { "PMCSelfTest.waypoint" };
            Find.WorldObjects.Add(site);
            Map map = null;
            Pawn scout = null;
            try
            {
                map = GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile, site.def);
                if (map == null)
                {
                    Fail("patrol waypoint: the site's map could not be generated");
                    return;
                }
                scout = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && !c.Fogged(map), map, 0f, out IntVec3 cell))
                    cell = CellFinder.RandomCell(map);
                GenSpawn.Spawn(scout, cell, map);

                SitePartWorker_PMCPatrolWaypoint.Advance(site);
                Check(map.listerThings.ThingsOfDef(ThingDefOf.SignalAction_Ambush).Count > 0 && !PatrolWaypoints.IsSwept(site),
                    "patrol waypoint: a waiting ambush keeps the waypoint unswept on arrival");
                map.generationTick -= SitePartWorker_PMCPatrolWaypoint.AmbushSpringTicks;
                SitePartWorker_PMCPatrolWaypoint.Advance(site);
                Check(map.listerThings.ThingsOfDef(ThingDefOf.SignalAction_Ambush).Count == 0 && PatrolWaypoints.AnyThreatLeft(map) && !PatrolWaypoints.IsSwept(site),
                    "patrol waypoint: the ambush springs an hour in, and the waypoint isn't swept while it fights");

                scout.DeSpawn();
                site.ShouldRemoveMapNow(out bool removeUnswept);
                GenSpawn.Spawn(scout, cell, map);
                Check(!removeUnswept, "patrol waypoint: leaving it unswept keeps the site on the world map");

                foreach (Pawn hostile in map.mapPawns.AllPawnsSpawned.Where(p => p.HostileTo(Faction.OfPlayer)).ToList())
                    hostile.Kill(null);
                SitePartWorker_PMCPatrolWaypoint.Advance(site);
                Check(PatrolWaypoints.IsSwept(site), "patrol waypoint: swept once the ambush is dead");
                scout.DeSpawn();
                site.ShouldRemoveMapNow(out bool removeSwept);
                Check(removeSwept, "patrol waypoint: a swept waypoint goes when the patrol leaves");
            }
            catch (System.Exception e)
            {
                Fail($"patrol waypoint map threw {e}");
            }
            finally
            {
                if (scout != null && !scout.Destroyed)
                    scout.Destroy();
                Map generated = map;
                LongEventHandler.ExecuteWhenFinished(() =>
                {
                    if (generated != null && Find.Maps.Contains(generated))
                    {
                        generated.mapDrawer.RegenerateEverythingNow();
                        Current.Game.DeinitAndRemoveMap(generated, notifyPlayer: false);
                    }
                    if (site.Spawned)
                        site.Destroy();
                });
            }
        }

        private static void RunRedeployment(Pawn officer, Pawn follower, Map map)
        {
            Faction pmc = PMCFaction.Faction;
            int standing = Standing.Value;
            Redeployment redeploy = Redeployment.Current;
            ContractTuning tuning = Redeployment.Tuning;
            Check(redeploy != null, "the game tracks redeployment orders");
            if (redeploy == null)
                return;
            WorldObject_PMCAssemblyArea AreaOf(Quest q) =>
                q?.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<WorldObject_PMCAssemblyArea>().FirstOrDefault();

            // Each quicktest makes a new random world, and some starts have no settleable tile 10-30 tiles away over
            // passable ground (a small island, say). HQ then rightly issues no order, so there is nothing to test.
            if (!QuestNode_Root_PMCRedeployment.TryFindArea(map.Tile, tuning, out _))
            {
                Skip($"redeployment: this world has no settleable area {tuning.areaDistance.min}-{tuning.areaDistance.max} tiles from the base");
                return;
            }

            // ---- an order, ignored ----
            Quest ignored = redeploy.Offer();
            Check(ignored != null && redeploy.PendingOrder == ignored, "HQ can issue a redeployment order");
            if (ignored != null)
            {
                WorldObject_PMCAssemblyArea area = AreaOf(ignored);
                int tiles = area == null ? -1 : Find.WorldGrid.TraversalDistanceBetween(map.Tile, area.Tile, passImpassable: false);
                Check(area != null && !area.Spawned && tiles >= tuning.areaDistance.min && TileFinder.IsValidTileForNewSettlement(area.Tile),
                    $"the order names a settleable area a journey away ({tiles} tiles)");
                string text = ignored.description.ToString();
                Check(!text.NullOrEmpty() && !text.Contains("ERR") && !text.Contains("["), "redeployment description resolves");
                Standing.Set(100);
                ignored.acceptanceExpireTick = Find.TickManager.TicksGame;
                redeploy.Update(Find.TickManager.TicksGame);
                Check(ignored.State == QuestState.EndedOfferExpired && Standing.Value == 100 - tuning.refusePenalty && redeploy.PendingOrder == null,
                    $"ignoring the order costs standing ({Standing.Value})");
                // Orders come only from won campaigns: however long the unit waits, HQ issues none on its own.
                redeploy.Update(Find.TickManager.TicksGame + 400 * GenDate.TicksPerDay);
                Check(redeploy.PendingOrder == null, "HQ issues no redeployment order outside a won campaign");
            }

            // ---- an order met: the unit's base is in the area (the area is moved onto the base) ----
            Quest met = redeploy.Offer();
            if (met != null)
            {
                WorldObject_PMCAssemblyArea area = AreaOf(met);
                var arrival = met.PartsListForReading.OfType<QuestPart_PMCRedeployArrival>().First();
                var choice = QuestPart_PMCRedeployChoice.Of(met);
                var split = met.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().First();
                area.Tile = map.Tile;
                AcceptQuest(met, officer);
                // Spawning moves a world object off an occupied tile (here, the base), to the nearest free one.
                float distance = Find.WorldGrid.ApproxDistanceInTiles(map.Tile, area.Tile);
                area.radius = UnityEngine.Mathf.Max(area.radius, UnityEngine.Mathf.CeilToInt(distance));
                Check(area.Spawned && Redeployment.WithinArea(map.Tile, area.Tile, area.radius),
                    $"accepting marks the area on the world map (moved {distance:0.0} tiles off the base, radius {area.radius}, same layer {map.Tile.Layer == area.Tile.Layer})");
                Check(Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_PMCRedeployTransport>().Any(l => l.quest == met && l.CanShowInLetterStack),
                    "accepting asks how the unit will travel");
                choice.Choose(QuestPart_PMCRedeployChoice.Transport.Own);
                Check(!choice.Open && met.PartsListForReading.OfType<QuestPart_PMCRedeployShuttles>().First().Ships.Count == 0
                    && !Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_PMCRedeployTransport>().Any(l => l.quest == met && l.CanShowInLetterStack),
                    "choosing our own transport sends no shuttles and closes the question");
                int needed = QuestPart_PMCRedeployArrival.MembersNeeded(tuning.memberFraction);
                int onBase = QuestPart_PMCSplitPerformance.Participants(map).Count;
                Check(arrival.ArrivedAt() == (onBase >= needed ? map : null), $"arrival needs {needed} members on a base in the area ({onBase} here)");
                int before = officer.royalty.GetFavor(pmc), followerBefore = follower.royalty.GetFavor(pmc);
                int expect = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.CeilToInt(split.pool / (float)onBase));
                arrival.CheckNow();
                Check(met.State == QuestState.EndedSuccess && officer.royalty.GetFavor(pmc) == before + expect && follower.royalty.GetFavor(pmc) == followerBefore,
                    $"arriving meets the order and pays the members on the new base ({officer.royalty.GetFavor(pmc) - before} of {expect})");
                Check(!area.Spawned, "the area marker is removed when the order ends");
            }

            // ---- an order accepted with company shuttles; left running for the save/load check ----
            Quest shuttled = redeploy.Offer();
            if (shuttled != null)
            {
                AcceptQuest(shuttled, officer);
                var choice = QuestPart_PMCRedeployChoice.Of(shuttled);
                var shuttles = shuttled.PartsListForReading.OfType<QuestPart_PMCRedeployShuttles>().First();
                int expected = shuttles.ShuttleCount(map);
                choice.Choose(QuestPart_PMCRedeployChoice.Transport.Shuttles);
                List<CompShuttle> comps = shuttles.Ships.Select(s => s.shipThing.TryGetComp<CompShuttle>()).ToList();
                Check(shuttles.Ships.Count == expected && expected >= 1, $"choosing company shuttles sends them ({shuttles.Ships.Count} of {expected})");
                Check(comps.Count > 0 && comps.All(c => c.permitShuttle && c.IsAllowed(follower) && c.IsAllowed(officer)),
                    "followers may board the company shuttles as well as members");
                Check(shuttled.State == QuestState.Ongoing && AreaOf(shuttled).Spawned, "the order stays open until the unit arrives");
                redeployQuestId = shuttled.id;
                redeployShips = shuttles.Ships.Count;
            }

            // ---- a shuttle landing where the unit already has a base ----
            int ships = Find.TransportShipManager.AllTransportShips.Count;
            var pod = new ActiveTransporterInfo();
            Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel);
            steel.stackCount = 20;
            pod.innerContainer.TryAdd(steel);
            new TransportersArrivalAction_PMCRedeploy().Arrived(new List<ActiveTransporterInfo> { pod }, map.Tile);
            Check(!TransportersArrivalAction_PMCRedeploy.CanSettle(map.Tile) && Find.TransportShipManager.AllTransportShips.Count == ships + 1,
                "a shuttle reaching an existing base lands on it");

            Standing.Set(standing);
        }

        /// <summary>Expects officer = 2Lt, soldier = Private. Leaves both ranks as they were; the officer keeps the Emergency Supplies permit.</summary>
        private static void RunPermits(Pawn officer, Pawn soldier, Pawn follower)
        {
            Faction pmc = PMCFaction.Faction;
            Check(soldier.royalty.GetPermitPoints(pmc) == 0, $"a private has no permit points ({soldier.royalty.GetPermitPoints(pmc)})");
            Check(officer.royalty.GetPermitPoints(pmc) == 2, $"a 2Lt has two permit points, one from sergeant ({officer.royalty.GetPermitPoints(pmc)})");
            Check(follower.royalty.GetPermitPoints(pmc) == 0, "a follower has no company permit points");
            Check(DefDatabase<RoyalTitlePermitDef>.AllDefs.Where(p => p.faction == PMC_DefOf.PMC_Company)
                    .All(p => p == PMC_DefOf.PMC_LightMortar ? p.minTitle == PMC_DefOf.PMC_Sergeant : Membership.IsOfficerRank(p.minTitle)),
                "the light mortar opens at sergeant, every other company permit at an officer rank");
            Check(!PMC_DefOf.PMC_EmergencySupplies.AvailableForPawn(soldier, pmc) && !PMC_DefOf.PMC_LightMortar.AvailableForPawn(soldier, pmc),
                "a private has no permit to take");
            Check(PMC_DefOf.PMC_EmergencySupplies.AvailableForPawn(officer, pmc) && PMC_DefOf.PMC_LightMortar.AvailableForPawn(officer, pmc)
                && !PMC_DefOf.PMC_FireMission.AvailableForPawn(officer, pmc), "a 2Lt may take emergency supplies or the mortar, but not a fire mission");
            Check(!PMC_DefOf.PMC_ReinforcementSquad.AvailableForPawn(officer, pmc) && PMC_DefOf.PMC_ReinforcementSquad.minTitle == PMC_DefOf.PMC_Captain,
                "reinforcements are the wider unit's backup: a captain's call, not a 2Lt's");
            Check(PMC_DefOf.PMC_FireMission.prerequisite == PMC_DefOf.PMC_LightMortar && PMC_DefOf.PMC_ReinforcementVeterans.minTitle == PMC_DefOf.PMC_Major,
                "fire missions build on the mortar; the veteran section needs a major");

            officer.royalty.AddPermit(PMC_DefOf.PMC_EmergencySupplies, pmc);
            Check(officer.royalty.HasPermit(PMC_DefOf.PMC_EmergencySupplies, pmc) && officer.royalty.HasAidPermit && officer.royalty.GetPermitPoints(pmc) == 1,
                "an officer buys emergency supplies with a permit point");

            new Dialog_InfoCard(officer);
            Check(PermitsCardUtility.selectedFaction == pmc, "a member's info card opens the permits card on the company");
            Faction before = Faction.OfEmpire;
            new Dialog_InfoCard(follower);
            Check(PermitsCardUtility.selectedFaction == before, "a follower's info card leaves the vanilla permit faction");

            // A permit left on a pawn (granted by another mod, say) still goes with the rank.
            soldier.royalty.AddPermit(PMC_DefOf.PMC_ReinforcementSquad, pmc);
            MembershipActions.DischargeHonorable(soldier);
            Check(!soldier.royalty.AllFactionPermits.Any(p => p.Faction == pmc) && !soldier.royalty.HasAidPermit, "discharge drops the company's permits");
            MembershipActions.Enlist(soldier);
            Check(Membership.RankOf(soldier) == PMC_DefOf.PMC_Private, "re-enlisted after the permit check");
        }

        /// <summary>Expects officer = 2Lt, soldier = Private, no other members and no active plans. Leaves them that way.</summary>
        private static void RunCommand(Pawn officer, Pawn soldier, Map map)
        {
            CommandDef tuning = PMC_DefOf.PMC_Command;
            CommandState command = PMCGameComponent.Instance.Command;

            // ---- Social bonus ----
            SkillRecord social = officer.skills?.GetSkill(SkillDefOf.Social);
            if (social != null)
            {
                int savedSocial = social.Level;
                social.Level = tuning.socialBonusThreshold;
                int withBonus = Capacity.CommandPoints(officer);
                social.Level = 0;
                int without = Capacity.CommandPoints(officer);
                social.Level = savedSocial;
                Check(withBonus == 3 + tuning.socialBonusPoints && without == 3, $"a sociable officer commands more ({without} to {withBonus})");
            }

            // ---- NCO command ----
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Private);
            int totalAsPrivate = Capacity.Total(), usedAsPrivate = Capacity.Used();
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Corporal);
            int totalAsCorporal = Capacity.Total(), usedAsCorporal = Capacity.Used();
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Sergeant);
            int totalAsSergeant = Capacity.Total();
            Check(totalAsCorporal == totalAsPrivate + 1 && usedAsCorporal == usedAsPrivate - 1 && totalAsSergeant == totalAsPrivate + 2,
                $"a corporal commands 1 and a sergeant 2, covering their own slot (total {totalAsPrivate}/{totalAsCorporal}/{totalAsSergeant}, used {usedAsPrivate}/{usedAsCorporal})");

            // ---- acting commander ----
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Corporal);
            MembershipActions.SetRank(officer, null);
            command.Update();
            Check(command.ActingCommander == soldier && soldier.health.hediffSet.HasHediff(PMC_DefOf.PMC_ActingCommander),
                $"with no officers the senior NCO takes acting command ({command.ActingCommander?.LabelShort ?? "none"})");
            Check(Capacity.Total() == tuning.actingCommanderPoints && Capacity.Used() == 0,
                $"acting commander provides slots and uses none ({Capacity.Used()}/{Capacity.Total()})");
            var paradeOfficer = new RitualRole_PMCOfficer { id = "officer", allowActingCommander = true };
            var enlistOfficer = new RitualRole_PMCOfficer { id = "officer" };
            Check(paradeOfficer.AppliesToPawn(soldier, out _, soldier) && !enlistOfficer.AppliesToPawn(soldier, out _, soldier),
                "acting commander presides over parades only");
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Sergeant);
            command.Update();
            Check(command.ActingCommander == soldier && Capacity.Total() == tuning.actingCommanderPoints && Capacity.Used() == 0,
                $"a sergeant in acting command gives the acting points in place of their own ({Capacity.Used()}/{Capacity.Total()})");
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Corporal);
            command.Update();
            Check(!command.Overstretched, "acting command keeps the unit from overstretch");
            int actingHeadcount = SupplyDrops.Headcount(new List<Map> { map })[map];
            Check(actingHeadcount == 1, $"HQ supplies the acting commander ({actingHeadcount} counted)");
            PlanManager actingPlans = PlanManager.Current;
            actingPlans.Recount();
            Check(actingPlans.Slots == tuning.actingCommanderPlanSlots && PlanManager.CanDoStaffWork(soldier),
                $"the acting commander gives {tuning.actingCommanderPlanSlots} plan slot and does staff work ({actingPlans.Slots} slots)");
            AcceptanceReport actingSolid = actingPlans.CanDraft(PMC_DefOf.PMC_FieldFortification, PlanTier.Solid);
            Check(actingPlans.ActingCommandOnly && !actingSolid.Accepted && actingSolid.Reason == "PMC_PlanActingBasicOnly".Translate().Resolve(),
                $"an acting commander can draft basic plans only ({actingSolid.Reason})");

            // ---- overstretch ----
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Private);
            command.Update();
            Check(command.ActingCommander == null && command.Overstretched && !command.Understrength,
                $"a private does not take acting command; the unit is overstretched ({Capacity.Used()}/{Capacity.Total()})");
            command.BackdateOverstretch((int)(tuning.overstretchGraceDays * GenDate.TicksPerDay) + 1);
            command.Update();
            Check(command.Understrength, "overstretch past the grace period is understrength");
            Check(UnityEngine.Mathf.Approximately(DrillRules.DrainFactor(soldier), tuning.understrengthDrillDrainFactor)
                && UnityEngine.Mathf.Approximately(CommandState.PlanUpkeepFactor, tuning.understrengthPlanUpkeepFactor),
                $"understrength speeds Drill drain and makes plans costlier ({DrillRules.DrainFactor(soldier):0.00}, upkeep x{CommandState.PlanUpkeepFactor:0.00})");
            {
                PlanManager costPlans = PlanManager.Current;
                PlanDef fort = PMC_DefOf.PMC_FieldFortification;
                float plain = (tuning.planUpkeepBase + tuning.planUpkeepPerMember * costPlans.UnitSize * fort.unitSizeScaling) * fort.upkeepFactor
                    * tuning.planTierUpkeepFactors[(int)PlanTier.Solid];
                Check(UnityEngine.Mathf.Approximately(costPlans.UpkeepPerDay(fort, PlanTier.Solid), plain * tuning.understrengthPlanUpkeepFactor)
                    && UnityEngine.Mathf.Approximately(costPlans.DraftCost(fort, PlanTier.Solid),
                        (tuning.planDraftBase + tuning.planDraftPerMember * costPlans.UnitSize) * fort.draftFactor * tuning.planTierDraftFactors[(int)PlanTier.Solid]),
                    "understrength raises plan upkeep, not draft cost");
            }
            Check(PMC_DefOf.PMC_CommandUnderstrength.Worker.CurrentState(soldier).Active, "understrength unsettles members");
            Check(new Alert_CommandUnderstrength().GetReport().active, "understrength alert shows");
            int counted = SupplyDrops.Headcount(new List<Map> { map })[map];
            Check(counted == 0, $"HQ does not supply soldiers beyond capacity ({counted} counted)");

            MembershipActions.SetRank(officer, PMC_DefOf.PMC_SecondLieutenant);
            command.Update();
            Check(!command.Overstretched && !command.Understrength && UnityEngine.Mathf.Approximately(DrillRules.DrainFactor(soldier), 1f),
                "restoring an officer ends understrength");
        }

        private static bool CanLearnStaffSkills(Pawn pawn) =>
            pawn.skills != null && !pawn.skills.GetSkill(SkillDefOf.Intellectual).TotallyDisabled && !pawn.skills.GetSkill(SkillDefOf.Social).TotallyDisabled;

        /// <summary>Expects officer = 2Lt, soldier = Private with no Performance. Leaves them that way.</summary>
        private static void RunCommissions(Pawn officer, Pawn soldier)
        {
            Faction pmc = PMCFaction.Faction;
            CommandDef tuning = PMC_DefOf.PMC_Command;
            SkillRecord intellectual = soldier.skills?.GetSkill(SkillDefOf.Intellectual);
            SkillRecord social = soldier.skills?.GetSkill(SkillDefOf.Social);
            if (intellectual == null || social == null)
            {
                Fail("test soldier has no skills");
                return;
            }
            int savedInt = intellectual.Level, savedSoc = social.Level;
            int cost = MembershipActions.CommissionCost;

            // ---- commission eligibility ----
            intellectual.Level = tuning.commissionMinIntellectual;
            social.Level = tuning.commissionMinSocial;
            soldier.royalty.SetFavor(pmc, cost + 3, notifyOnFavorChanged: false);
            Check(!MembershipActions.CanBeCommissioned(soldier).Accepted, "a private is not eligible for a commission");
            int totalAsPrivate = Capacity.Total(), usedAsPrivate = Capacity.Used();
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Sergeant);
            Check(Capacity.Total() == totalAsPrivate + 2 && Capacity.Used() == usedAsPrivate - 1,
                $"a sergeant commands two soldiers and covers their own slot ({usedAsPrivate}/{totalAsPrivate} to {Capacity.Used()}/{Capacity.Total()})");
            Check(soldier.abilities?.GetAbility(PMC_DefOf.PMC_Charge, includeTemporary: true) != null
                && soldier.abilities.GetAbility(PMC_DefOf.PMC_HoldTheLine, includeTemporary: true) == null,
                "a sergeant can order a charge");
            Check(soldier.royalty.GetPermitPoints(pmc) == 1 && PMC_DefOf.PMC_LightMortar.AvailableForPawn(soldier, pmc),
                $"a sergeant has a permit point for the light mortar ({soldier.royalty.GetPermitPoints(pmc)})");
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_SergeantMajor);
            Check(soldier.abilities?.GetAbility(PMC_DefOf.PMC_Charge, includeTemporary: true) != null
                && soldier.abilities.GetAbility(PMC_DefOf.PMC_HoldTheLine, includeTemporary: true) != null,
                "a sergeant major can order a charge and to hold the line");
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Sergeant);
            soldier.royalty.SetFavor(pmc, cost + 3, notifyOnFavorChanged: false); // a rank change resets Performance
            AcceptanceReport eligible = MembershipActions.CanBeCommissioned(soldier);
            Check(eligible.Accepted, $"a capable sergeant with the Performance can be commissioned ({eligible.Reason})");
            var commissionRole = new RitualRole_CommissionCandidate { id = "candidate" };
            Check(commissionRole.AppliesToPawn(soldier, out _, soldier) && !commissionRole.AppliesToPawn(officer, out _, soldier),
                "only eligible soldiers can be commission candidates");
            social.Level = tuning.commissionMinSocial - 1;
            Check(!MembershipActions.CanBeCommissioned(soldier).Accepted, "too little Social bars a commission");
            social.Level = tuning.commissionMinSocial;
            soldier.royalty.SetFavor(pmc, cost - 1, notifyOnFavorChanged: false);
            Check(!MembershipActions.CanBeCommissioned(soldier).Accepted, "too little Performance bars a commission");

            // ---- commission ----
            soldier.royalty.SetFavor(pmc, cost + 3, notifyOnFavorChanged: false);
            int before = Capacity.Total(), pointsAsSergeant = Capacity.CommandPoints(soldier);
            bool done = MembershipActions.Commission(soldier);
            Check(done && Membership.RankOf(soldier) == PMC_DefOf.PMC_SecondLieutenant && soldier.royalty.GetFavor(pmc) == 3,
                $"commission makes a 2Lt and spends exactly its cost ({Membership.RankOf(soldier)?.defName}, {soldier.royalty.GetFavor(pmc)} left)");
            Check(Capacity.Total() == before - pointsAsSergeant + Capacity.CommandPoints(soldier), $"a new officer adds command slots ({before} to {Capacity.Total()})");

            // ---- officer promotions need a presider at or above the target ----
            soldier.royalty.SetFavor(pmc, PMC_DefOf.PMC_Lieutenant.favorCost, notifyOnFavorChanged: false);
            var candidateRole = new RitualRole_PromotionCandidate { id = "candidate" };
            Check(!MembershipActions.CanPresideOver(officer, soldier) && !MembershipActions.AnyLocalPresiderFor(soldier)
                && !candidateRole.AppliesToPawn(soldier, out _, soldier), "a 2Lt does not promote another 2Lt to lieutenant");
            MembershipActions.SetRank(officer, PMC_DefOf.PMC_Captain);
            Check(MembershipActions.CanPresideOver(officer, soldier) && candidateRole.AppliesToPawn(soldier, out _, soldier),
                "a captain can promote a 2Lt to lieutenant");
            Check(!MembershipActions.CanPresideOver(soldier, soldier), "nobody presides over their own promotion");
            Check(MembershipActions.Promote(soldier) && Membership.RankOf(soldier) == PMC_DefOf.PMC_Lieutenant, "officer promotion within the officer track");

            // ---- soldiers: any officer ----
            MembershipActions.SetRank(officer, PMC_DefOf.PMC_SecondLieutenant);
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Private);
            soldier.royalty.SetFavor(pmc, PMC_DefOf.PMC_Corporal.favorCost, notifyOnFavorChanged: false);
            Check(MembershipActions.CanPresideOver(officer, soldier) && candidateRole.AppliesToPawn(soldier, out _, soldier), "any officer promotes soldiers");

            soldier.royalty.SetFavor(pmc, 0, notifyOnFavorChanged: false);
            intellectual.Level = savedInt;
            social.Level = savedSoc;
        }

        private static Pawn GenerateCompanyPawn(PawnKindDef kind) =>
            PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, PMCFaction.Faction, mustBeCapableOfViolence: true,
                developmentalStages: DevelopmentalStage.Adult, canGeneratePawnRelations: false));

        /// <summary>Expects officer = 2Lt and the unit at full standing. Leaves the officer as 2Lt.</summary>
        private static void RunReplacements(Pawn officer)
        {
            CommandDef tuning = PMC_DefOf.PMC_Command;
            CommandState command = PMCGameComponent.Instance.Command;
            Faction player = Faction.OfPlayer;

            // ---- only PMC routes keep status ----
            Pawn stray = GenerateCompanyPawn(PMC_DefOf.PMC_Recruit);
            MembershipActions.SetRank(stray, PMC_DefOf.PMC_Corporal);
            stray.SetFaction(player);
            Check(Membership.RankOf(stray) == null, "a ranked company pawn joining by another route loses the rank");

            Pawn sent = GenerateCompanyPawn(PMC_DefOf.PMC_Recruit);
            Dispatch.Prepare(sent, PMC_DefOf.PMC_Private, tuning.recruitMaxCombatSkill);
            Check(Dispatch.IsDispatched(sent) && !sent.health.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_Dispatched).Visible,
                "dispatched personnel carry a hidden marker");
            sent.SetFaction(player);
            Check(Membership.IsSoldier(sent) && !Dispatch.IsDispatched(sent), "dispatched personnel join with their rank");
            int shooting = sent.skills?.GetSkill(SkillDefOf.Shooting)?.Level ?? 0;
            Check(shooting <= tuning.recruitMaxCombatSkill, $"recruits arrive green (Shooting {shooting})");

            // ---- deliveries ----
            Quest recruits = Replacements.SendRecruits(1);
            Pawn recruit = recruits?.PartsListForReading.OfType<QuestPart_JoinPlayer>().FirstOrDefault()?.pawns.FirstOrDefault();
            Check(recruits != null && recruits.State == QuestState.Ongoing, $"HQ recruit delivery starts ({recruits?.State})");
            Check(recruit != null && recruit.Faction == player && Membership.RankOf(recruit) == PMC_DefOf.PMC_Private && !Dispatch.IsDispatched(recruit),
                $"delivered recruit joins as a private ({recruit?.Faction?.Name}, {Membership.RankOf(recruit)?.defName})");

            // ---- the guaranteed replacement officer ----
            MembershipActions.SetRank(officer, null);
            command.Update();
            Check(command.ReplacementDueTick != CommandState.NotScheduled, "losing the last officer schedules a replacement");
            command.ForceReplacementDue();
            command.Update();
            Quest offer = command.PendingReplacement;
            Pawn replacement = offer?.PartsListForReading.OfType<QuestPart_JoinPlayer>().FirstOrDefault()?.pawns.FirstOrDefault();
            Check(offer != null && offer.State == QuestState.NotYetAccepted, $"HQ offers a replacement officer ({offer?.State})");
            Check(replacement != null && Membership.RankOf(replacement) == PMC_DefOf.PMC_SecondLieutenant && Dispatch.IsDispatched(replacement),
                "the offered officer is a dispatched second lieutenant");
            int standingBefore = Standing.Value;
            if (offer != null)
            {
                offer.acceptanceExpireTick = Find.TickManager.TicksGame;
                command.Update();
                Check(Standing.Value == standingBefore - tuning.penaltyRefusedReplacement && command.PendingReplacement == null
                    && command.ReplacementDueTick != CommandState.NotScheduled,
                    $"a lapsed offer costs standing and HQ tries again ({standingBefore} to {Standing.Value})");
                // The lapse may already have ended the offer; ending a historical quest again logs an error.
                if (!offer.Historical)
                    offer.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
            }
            Standing.Set(100);
            MembershipActions.SetRank(officer, PMC_DefOf.PMC_SecondLieutenant);
            command.Update();
            Check(command.ReplacementDueTick == CommandState.NotScheduled, "an officer on duty cancels the replacement schedule");

            // ---- troop rewards ----
            var parms = new RewardsGeneratorParams { giverFaction = PMCFaction.Faction };
            int free = Capacity.Free();
            Patch_RewardsGenerator_GenerateThingReward.Prefix(ref parms);
            Check(parms.thingRewardItemsOnly == (free <= 0), $"troop rewards follow free slots ({free} free, items only {parms.thingRewardItemsOnly})");
        }

        /// <summary>Expects officer = 2Lt as the only officer. Leaves them a 2Lt with no Performance.</summary>
        private static void RunBoard(Pawn officer, Thing flagpole, Map map)
        {
            Faction pmc = PMCFaction.Faction;
            CommandDef tuning = PMC_DefOf.PMC_Command;
            CommandState command = PMCGameComponent.Instance.Command;
            command.ResetBoardCooldown();

            // ---- requesting a board ----
            officer.royalty.SetFavor(pmc, 0, notifyOnFavorChanged: false);
            Check(!Board.CanRequest().Accepted, "no board without an officer who needs one");
            officer.royalty.SetFavor(pmc, PMC_DefOf.PMC_Lieutenant.favorCost, notifyOnFavorChanged: false);
            Check(Board.OfficersNeedingBoard().Contains(officer) && Board.CanRequest().Accepted, "an officer nobody outranks needs a board");
            Command_Action gizmo = flagpole.GetGizmos().OfType<Command_Action>().FirstOrDefault(g => g.defaultLabel == "PMC_CommandRequestBoard".Translate());
            Check(gizmo != null && !gizmo.Disabled, "the colors offer an enabled board request");

            Quest quest = Board.Request(map, sendLetter: false);
            Check(quest != null && quest.State == QuestState.Ongoing, $"HQ sends a promotion board ({quest?.State})");
            QuestPart_PMCBoardLord boardPart = quest?.PartsListForReading.OfType<QuestPart_PMCBoardLord>().FirstOrDefault();
            Check(boardPart != null && Membership.RankOf(boardPart.visitor) == PMC_DefOf.PMC_Colonel && boardPart.visitor.Faction == pmc,
                "the board's visitor is a company colonel");
            CompShuttle shuttle = boardPart?.shuttle.TryGetComp<CompShuttle>();
            Check(shuttle != null && shuttle.requiredPawns.Count == 1 + tuning.boardEscortCount, $"the visitor flies with an escort ({shuttle?.requiredPawns.Count})");
            var penalties = quest?.PartsListForReading.OfType<QuestPart_FactionGoodwillChange>().Select(p => p.change).ToList() ?? new List<int>();
            Check(penalties.Contains(-tuning.penaltyVisitorLost) && penalties.Contains(-tuning.penaltyEscortLost), "losing the visitor or escort costs standing");
            Check(!Board.CanRequest().Accepted && command.BoardCooldownTicksLeft > 0, "one board at a time, then a cooldown");
            quest?.End(QuestEndOutcome.Unknown, sendLetter: false);

            // ---- the board sits (lord made by hand: the shuttle only lands in game time) ----
            var target = new TargetInfo(flagpole);
            RitualObligationTargetFilter colors = DefDatabase<RitualObligationTargetFilterDef>.GetNamed("PMC_BoardColors").GetInstance();
            Check(!colors.CanUseTarget(target, null).canUse, "no board at the colors while nobody from HQ is waiting");

            Pawn visitor = GenerateCompanyPawn(PMC_DefOf.PMC_Officer);
            MembershipActions.SetRank(visitor, PMC_DefOf.PMC_Colonel);
            GenSpawn.Spawn(visitor, CellFinder.RandomClosewalkCellNear(flagpole.Position, map, 4), map);
            var job = new LordJob_PMCBoardVisit(visitor, null, visitor.Position, GenDate.TicksPerDay);
            Verse.AI.Group.Lord lord = Verse.AI.Group.LordMaker.MakeNewLord(pmc, job, map, new[] { visitor });
            QuestUtility.AddQuestTag(ref lord.questTags, "PMCSelfTest.board");
            Check(Board.WaitingVisit(map) == job && colors.CanUseTarget(target, null).canUse, "the board can sit while HQ's officer waits");
            var role = new RitualRole_BoardCandidate { id = "candidate" };
            Check(role.AppliesToPawn(officer, out _, target) && !role.AppliesToPawn(visitor, out _, target), "the board takes the unit's officers as candidates");

            RitualOutcomeEffectWorker_Board.Apply(map, new[] { officer }, proud: true, out List<Pawn> promoted);
            Check(promoted.Contains(officer) && Membership.RankOf(officer) == PMC_DefOf.PMC_Lieutenant, "the board promotes an officer nobody local outranks");
            Check(Board.WaitingVisit(map) == null && lord.CurLordToil != null, "after the board, HQ's officer heads home");

            lord.lordManager.RemoveLord(lord);
            visitor.Destroy();
            MembershipActions.SetRank(officer, PMC_DefOf.PMC_SecondLieutenant);
            officer.royalty.SetFavor(pmc, 0, notifyOnFavorChanged: false);
            command.ResetBoardCooldown();
        }

        private static void RunTraining(Pawn officer, Pawn soldier, Pawn follower, Thing flagpole, Map map)
        {
            // ---- Drill need and hediff ----
            Need_Drill drill = DrillRules.NeedOf(soldier);
            Check(drill != null, "soldier has the Drill need");
            Check(DrillRules.NeedOf(officer) != null, "officer has the Drill need");
            Check(DrillRules.NeedOf(follower) == null, "follower has no Drill need");
            if (drill == null)
                return;
            DrillRules.SetLevel(soldier, 0.6f);
            Hediff drilled = soldier.health.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_Drilled);
            Check(drilled != null && UnityEngine.Mathf.Abs(drilled.Severity - 0.6f) < 0.001f && drilled.CurStageIndex == 2,
                $"Drill hediff mirrors the level (stage {drilled?.CurStageIndex})");
            StatDef aim = DefDatabase<StatDef>.GetNamed("AimingDelayFactor");
            DrillRules.SetLevel(soldier, 0.1f);
            float rustyAim = soldier.GetStatValue(aim);
            DrillRules.SetLevel(soldier, 0.9f);
            float sharpAim = soldier.GetStatValue(aim);
            // The final stat can sit at its clamp for some generated pawns, so check the stage factor and that the stat never worsens.
            StatModifier stageAim = soldier.health.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_Drilled)?.CurStage?.statFactors?.FirstOrDefault(m => m.stat == aim);
            Check(stageAim != null && stageAim.value < 1f && sharpAim <= rustyAim, $"sharp drill shortens aiming time (factor {stageAim?.value:0.00}, stat {rustyAim:0.00} to {sharpAim:0.00})");
            SkillRecord shooting = soldier.skills?.GetSkill(SkillDefOf.Shooting), cooking = soldier.skills?.GetSkill(SkillDefOf.Cooking);
            if (shooting != null && cooking != null && !shooting.TotallyDisabled && !cooking.TotallyDisabled)
            {
                Passion savedShooting = shooting.passion, savedCooking = cooking.passion;
                shooting.passion = cooking.passion = Passion.Minor;
                float sharpShootRate = shooting.LearnRateFactor(), sharpCookRate = cooking.LearnRateFactor();
                DrillRules.SetLevel(soldier, 0.1f);
                float rustyShootRate = shooting.LearnRateFactor(), rustyCookRate = cooking.LearnRateFactor();
                shooting.passion = savedShooting;
                cooking.passion = savedCooking;
                Check(sharpShootRate > rustyShootRate * 1.2f && UnityEngine.Mathf.Approximately(sharpCookRate, rustyCookRate),
                    $"high drill speeds up Shooting learning only ({rustyShootRate:0.00} to {sharpShootRate:0.00}; Cooking {rustyCookRate:0.00} to {sharpCookRate:0.00})");
            }

            Find.Selector.ClearSelection();
            Find.Selector.Select(soldier, playSound: false, forceDesignatorDeselect: false);
            Check(soldier.GetGizmos().OfType<Gizmo_DrillTarget>().Any(), "Drill target slider on the selected member");
            Find.Selector.ClearSelection();

            // Drain over 0.1 day, in the top band and the bottom band.
            DrillRules.SetLevel(soldier, 0.8f);
            for (int i = 0; i < 40; i++)
                drill.NeedInterval();
            float highDrop = 0.8f - drill.CurLevel;
            DrillRules.SetLevel(soldier, 0.2f);
            for (int i = 0; i < 40; i++)
                drill.NeedInterval();
            float lowDrop = 0.2f - drill.CurLevel;
            Check(UnityEngine.Mathf.Abs(highDrop - Need_Drill.HighDrainPerDay * 0.1f) < 0.001f && UnityEngine.Mathf.Abs(lowDrop - Need_Drill.LowDrainPerDay * 0.1f) < 0.001f,
                $"Drill drains by band ({highDrop:0.0000} high, {lowDrop:0.0000} low per 0.1 day)");
            DrillRules.SetLevel(soldier, 0.65f);
            drill.Gain(0.05f);
            float afterDrill = drill.CurLevel;
            for (int i = 0; i < 40; i++)
                drill.NeedInterval();
            bool held = UnityEngine.Mathf.Approximately(drill.CurLevel, afterDrill) && drill.InGrace;
            drill.ResetGrace(inGrace: false);
            for (int i = 0; i < 40; i++)
                drill.NeedInterval();
            Check(held && drill.CurLevel < afterDrill, $"after drilling, Drill holds for {Need_Drill.GraceTicks.ToStringTicksToPeriod()} before it fades");
            Check(UnityEngine.Mathf.Approximately(RitualOutcomeEffectWorker_Enlist.DrillSeed(1f), 0.5f) && UnityEngine.Mathf.Approximately(RitualOutcomeEffectWorker_Enlist.DrillSeed(0f), 0.15f),
                "enlistment quality seeds starting Drill (15% to 50%)");

            // ---- timetable ----
            for (int h = 0; h < 24; h++)
                soldier.timetable.SetAssignment(h, PMC_DefOf.PMC_Drill);
            float work = -1f, rest = -1f;
            try
            {
                work = new JobGiver_Work().GetPriority(soldier);
                rest = new JobGiver_GetRest().GetPriority(soldier);
            }
            catch (Exception e)
            {
                Fail("vanilla priorities threw in a Drill hour: " + e.GetType().Name);
            }
            Check(work == 2f && rest >= 0f, $"work and rest priorities answer for Drill hours ({work}, {rest})");
            Check(new JobGiver_Drill().GetPriority(soldier) == JobGiver_Drill.DrillHourPriority, "drilling is top priority in a Drill hour");
            DrillRules.SetLevel(soldier, 1f);
            Check(new JobGiver_Drill().GetPriority(soldier) == JobGiver_Drill.DrillHourPriority, "members drill through Drill hours even with a full meter");
            for (int h = 0; h < 24; h++)
                soldier.timetable.SetAssignment(h, TimeAssignmentDefOf.Anything);
            drill.Target = 0.6f;
            DrillRules.SetLevel(soldier, 0.3f);
            Check(new JobGiver_Drill().GetPriority(soldier) == JobGiver_Drill.FreeTimePriority, "below target, members drill in free time");
            DrillRules.SetLevel(soldier, 0.7f);
            Check(new JobGiver_Drill().GetPriority(soldier) == 0f, "at target, no free-time drilling");
            // The sorter colonists actually use is the one that also holds JobGiver_Work (MainColonistBehaviorCore).
            Verse.AI.ThinkNode colonistSorter = soldier.thinker.MainThinkNodeRoot.ThisAndChildrenRecursive
                .FirstOrDefault(n => n is Verse.AI.ThinkNode_PrioritySorter && n.subNodes.Any(c => c is JobGiver_Work));
            Check(colonistSorter != null && colonistSorter.subNodes.Any(n => n is JobGiver_Drill), "the colonist needs/work sorter includes drilling");

            // ---- activities ----
            Check(JobGiver_Drill.CanUse(soldier, (Building)flagpole, flagpole.def.GetModExtension<DrillActivityExtension>(), out _), "members can form up at the unit colors");
            ThingDef beacon = DefDatabase<ThingDef>.GetNamed("PMC_SupplyBeacon");
            Check(beacon.designationCategory == null && beacon.tradeability == Tradeability.None, "PMC_SupplyBeacon is shelved: not buildable or tradeable");
            // The dummy faces its interaction cell: at North (the default) the pawn stands south and sees the front.
            ThingDef dummyDef = PMC_DefOf.PMC_SparringDummy;
            Graphic dummyGraphic = dummyDef.graphic;
            string TexAt(Rot4 rot) => dummyGraphic.MatAt(rot).mainTexture?.name;
            Check(dummyGraphic is Graphic_Multi && TexAt(Rot4.North) == "SparringDummy_north" && TexAt(Rot4.South) == "SparringDummy_south"
                && TexAt(Rot4.East) == "SparringDummy_east" && dummyGraphic.WestFlipped,
                $"the sparring dummy has its own art for every rotation ({TexAt(Rot4.North)}, {TexAt(Rot4.East)}, {TexAt(Rot4.South)})");
            Check(ThingUtility.InteractionCellWhenAt(dummyDef, IntVec3.Zero, Rot4.North, map) == new IntVec3(0, 0, -1),
                "at the default rotation, the dummy's training spot is in front of it (south)");
            // The firing range picks one of several rotation sets (different bullet holes) per target.
            var targets = PMC_DefOf.PMC_FiringRange.graphic as Graphic_Random;
            List<Graphic> targetSets = targets == null ? new List<Graphic>()
                : Enumerable.Range(0, targets.SubGraphicsCount).Select(i => targets.SubGraphicAtIndex(i)).ToList();
            string FrontOf(Graphic g) => g.MatAt(Rot4.North).mainTexture?.name;
            Check(targetSets.Count >= 2 && targetSets.All(g => g is Graphic_Multi && g.WestFlipped && g.MatAt(Rot4.South).mainTexture != null)
                && targetSets.Select(FrontOf).Distinct().Count() == targetSets.Count,
                $"the firing range has {targetSets.Count} target variants, each with its own front ({string.Join(", ", targetSets.Select(FrontOf))})");
            // The operations table is a standard 3x1 bench: officer in front of the middle cell. North is the South art
            // mirrored, and West mirrors East; each rotation has its stuff-color mask.
            ThingDef tableDef = PMC_DefOf.PMC_OperationsTable;
            Graphic tableGraphic = tableDef.graphic;
            string TableTex(Rot4 r) => tableGraphic.MatAt(r).mainTexture?.name;
            string TableMask(Rot4 r) => tableGraphic.MatAt(r).GetTexture(ShaderPropertyIDs.MaskTex)?.name;
            Check(tableGraphic is Graphic_Multi && tableGraphic.WestFlipped && tableGraphic.Shader == ShaderDatabase.CutoutComplex
                && TableTex(Rot4.North) == "OperationsTable_north" && TableTex(Rot4.South) == "OperationsTable_south" && TableTex(Rot4.East) == "OperationsTable_east"
                && TableMask(Rot4.North) == "OperationsTable_northm" && TableMask(Rot4.South) == "OperationsTable_southm" && TableMask(Rot4.East) == "OperationsTable_eastm",
                $"the operations table has art and a stuff mask for each rotation (South {TableTex(Rot4.South)}/{TableMask(Rot4.South)}, East {TableTex(Rot4.East)}/{TableMask(Rot4.East)})");
            Check(tableDef.size == new IntVec2(3, 1) && tableDef.interactionCellOffset == new IntVec3(0, 0, -1),
                "the operations table is 3x1 with the officer in front of the middle");
            Thing range = SpawnBuilding(PMC_DefOf.PMC_FiringRange, soldier.Position, map);
            DrillActivityExtension rangeExt = PMC_DefOf.PMC_FiringRange.GetModExtension<DrillActivityExtension>();
            soldier.equipment?.DestroyAllEquipment();
            Check(range != null && !JobGiver_Drill.CanUse(soldier, (Building)range, rangeExt, out _), "unarmed member is not sent to the firing range");
            var rifle = (ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle"));
            soldier.equipment?.AddEquipment(rifle);
            Check(range != null && JobGiver_Drill.CanUse(soldier, (Building)range, rangeExt, out _), "armed member can use the firing range");
            Verse.AI.Job job = JobGiver_Drill.TryMakeDrillJob(soldier);
            Check(job != null && job.def == PMC_DefOf.PMC_DrillJob, $"drill job found ({job?.targetA.Thing?.def.defName ?? "none"})");
            Check(job?.targetA.Thing == range, $"a free firing range beats forming up at the colors ({job?.targetA.Thing?.def.defName ?? "none"})");

            // Real meals before rations: food choice scores only the ration's first fatigue stage, so the offset must carry it.
            Thing ration = ThingMaker.MakeThing(PMC_DefOf.PMC_Ration), meal = ThingMaker.MakeThing(ThingDefOf.MealSimple);
            float rationScore = FoodUtility.FoodOptimality(soldier, ration, ration.def, 0f), mealScore = FoodUtility.FoodOptimality(soldier, meal, meal.def, 30f);
            Check(rationScore < mealScore - 30f, $"a simple meal 30 cells away beats a ration at hand ({mealScore:0} against {rationScore:0})");

            // End to end: in a Drill hour the colonist's own sorter hands out a drill job, and it starts.
            for (int h = 0; h < 24; h++)
                soldier.timetable.SetAssignment(h, PMC_DefOf.PMC_Drill);
            DrillRules.SetLevel(soldier, 0.5f);
            soldier.needs.food?.SetInitialLevel();
            soldier.needs.rest?.SetInitialLevel();
            Verse.AI.ThinkResult issued = colonistSorter?.TryIssueJobPackage(soldier, default) ?? Verse.AI.ThinkResult.NoJob;
            Check(issued.Job?.def == PMC_DefOf.PMC_DrillJob, $"in a Drill hour the colonist think tree issues a drill job ({issued.Job?.def?.defName ?? "none"})");
            if (issued.Job?.def == PMC_DefOf.PMC_DrillJob)
            {
                soldier.jobs.StartJob(issued.Job, Verse.AI.JobCondition.InterruptForced);
                Check(soldier.CurJobDef == PMC_DefOf.PMC_DrillJob, "the drill job starts");
                soldier.jobs.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);
            }
            for (int h = 0; h < 24; h++)
                soldier.timetable.SetAssignment(h, TimeAssignmentDefOf.Anything);

            // ---- plans ----
            PlanManager plans = PMCGameComponent.Instance.Plans;
            CommandDef planTuning = PMC_DefOf.PMC_Command;
            PlanDef training = PMC_DefOf.PMC_TrainingPlan;
            plans.ClearForTest();
            plans.Recount();
            Check(PlanManager.PlanSlots(officer) == 1 && PlanManager.PlanSlots(soldier) == 0 && plans.Slots >= 1,
                $"a 2Lt gives one plan slot, soldiers none ({plans.Slots} slots)");
            int unitSize = plans.UnitSize;
            float understrengthUpkeep = CommandState.PlanUpkeepFactor;
            Check(UnityEngine.Mathf.Approximately(plans.UpkeepPerDay(training, PlanTier.Basic), (planTuning.planUpkeepBase + planTuning.planUpkeepPerMember * unitSize) * understrengthUpkeep)
                && UnityEngine.Mathf.Approximately(plans.DraftCost(training, PlanTier.Basic), planTuning.planDraftBase + planTuning.planDraftPerMember * unitSize),
                $"upkeep and draft cost grow with unit size ({unitSize}: {plans.UpkeepPerDay(training, PlanTier.Basic):0.0}/day, {plans.DraftCost(training, PlanTier.Basic):0.0} h)");
            Check(UnityEngine.Mathf.Approximately(plans.DraftCost(training, PlanTier.Solid), plans.DraftCost(training, PlanTier.Basic) * planTuning.planTierDraftFactors[1])
                && UnityEngine.Mathf.Approximately(plans.DraftCost(training, PlanTier.Comprehensive), plans.DraftCost(training, PlanTier.Basic) * planTuning.planTierDraftFactors[2])
                && UnityEngine.Mathf.Approximately(plans.UpkeepPerDay(training, PlanTier.Comprehensive), plans.UpkeepPerDay(training, PlanTier.Basic) * planTuning.planTierUpkeepFactors[2])
                && plans.DraftCost(training, PlanTier.Comprehensive) > plans.DraftCost(training, PlanTier.Solid),
                $"higher tiers cost more to draft and keep ({plans.DraftCost(training, PlanTier.Basic):0.#} / {plans.DraftCost(training, PlanTier.Solid):0.#} / {plans.DraftCost(training, PlanTier.Comprehensive):0.#} h)");
            PlanDef intel = PMC_DefOf.PMC_Intelligence;
            Check(UnityEngine.Mathf.Approximately(plans.DraftCost(intel, PlanTier.Basic), planTuning.planDraftBase * intel.draftFactor),
                $"an intelligence estimate costs the same at any unit size ({plans.DraftCost(intel, PlanTier.Basic):0.#} h)");
            foreach (PlanDef planDef in DefDatabase<PlanDef>.AllDefsListForReading)
            {
                var weakMelee = planDef.hediff.stages.SelectMany(s => s.statOffsets ?? new List<StatModifier>())
                    .Where(m => m.stat == StatDefOf.MeleeHitChance && m.value < 0.5f).ToList();
                if (weakMelee.Count > 0)
                    Check(false, $"{planDef.defName}: melee hit chance offsets are in skill levels (found {weakMelee[0].value})");
            }
            Check(DefDatabase<PlanDef>.AllDefsListForReading.All(d => d.tiers?.Count == PlanTierUtility.Count && d.hediff.stages.Count == PlanTierUtility.Count),
                "every plan has three tiers and a hediff stage for each");
            var table = SpawnBuilding(PMC_DefOf.PMC_OperationsTable, officer.Position, map) as Building_OperationsTable;
            Check(table != null, "operations table placed");
            if (table == null)
                return;
            var staff = (WorkGiver_StaffWork)DefDatabase<WorkGiverDef>.GetNamed("PMC_DoStaffWork").Worker;
            Check(staff.ShouldSkip(officer), "with nothing to plan, officers do no staff work");
            Check(plans.CanDraft(training).Accepted, "a plan can be drafted");
            plans.StartDraft(training);
            float cost = plans.Draft?.cost ?? 0f;
            Check(plans.Draft?.def == training && plans.Draft.tier == PlanTier.Basic && !plans.CanDraft(training).Accepted, "drafting starts, once per plan and tier");
            bool skip = staff.ShouldSkip(officer), hasJob = staff.HasJobOnThing(officer, table);
            Check(!skip && hasJob, $"officer takes staff work while drafting (skip {skip}, job {hasJob}, reserve {officer.CanReserve(table)}, " +
                $"spot {officer.CanReserveSittableOrSpot(table.InteractionCell)}, reach {officer.CanReach(table, Verse.AI.PathEndMode.InteractionCell, Danger.Deadly)}, " +
                $"officer job {officer.CurJobDef?.defName}, reserved by {map.reservationManager.FirstRespectedReserver(table, officer)?.LabelShort ?? "none"})");
            Check(staff.ShouldSkip(soldier), "soldiers do no staff work");
            float perTick = JobDriver_StaffWork.HoursPerTick(officer, table);
            Check(perTick > 0f && officer.GetStatValue(PMC_DefOf.PMC_PlanningSpeed) > 0.1f,
                $"staff work produces staff hours ({perTick * PlanManager.TicksPerStaffHour:0.00} per hour of work)");
            plans.AddStaffHours(officer, cost * 0.5f);
            Check(plans.Draft != null && UnityEngine.Mathf.Approximately(plans.Draft.progress, cost * 0.5f), "staff hours go to the draft");
            plans.CancelDraft();
            Check(plans.Draft == null && plans.SuspendedDraft?.def == training, "a cancelled draft is set aside");
            plans.StartDraft(training);
            Check(plans.Draft != null && UnityEngine.Mathf.Approximately(plans.Draft.progress, cost * 0.5f), "restarting the same plan resumes its progress");
            plans.AddStaffHours(officer, cost);
            Plan plan = plans.ActivePlan(training);
            Check(plan != null && plans.Draft == null && plan.inEffect && UnityEngine.Mathf.Approximately(plan.readinessDays, training.BufferDays),
                "a finished draft goes active, with a full buffer");
            Check(plan != null && plan.tier == PlanTier.Basic, "a finished draft runs at the tier it was drafted at");
            Check(!plans.WantsStaffWork && staff.ShouldSkip(officer), "with every buffer full, officers do other things");
            Check(plans.ProducedPerDay(officer) > 0f && plans.ProducedPerDay() >= plans.ProducedPerDay(officer), "staff hours are recorded per officer");
            plans.Upkeep();
            Check(soldier.health.hediffSet.HasHediff(training.hediff) && officer.health.hediffSet.HasHediff(training.hediff)
                && !follower.health.hediffSet.HasHediff(training.hediff), "plan effect reaches members only");
            Check(DrillRules.GainFactor(soldier) > 1f && DrillRules.DrainFactor(soldier) < 1f,
                $"training plan speeds Drill ({DrillRules.GainFactor(soldier):0.00} gain, {DrillRules.DrainFactor(soldier):0.00} drain)");

            if (plan != null)
            {
                // Tier effects are the def's numbers, exactly; an upgrade drafts the difference and keeps the plan running.
                float PlanDrillGain()
                {
                    float g = 1f;
                    PlanManager.ApplyDrillGain(ref g);
                    return g;
                }
                int StageOf(Pawn p) => p.health.hediffSet.GetFirstHediffOfDef(training.hediff)?.CurStageIndex ?? -1;
                Check(UnityEngine.Mathf.Approximately(PlanDrillGain(), training.EffectsAt(PlanTier.Basic).drillGainFactor) && StageOf(soldier) == 0,
                    $"a basic training plan gives its basic numbers (gain x{PlanDrillGain():0.00}, stage {StageOf(soldier)})");
                plans.StartDraft(training, PlanTier.Solid);
                Check(plans.Draft != null && plans.Draft.upgrade && plans.Draft.fromTier == PlanTier.Basic
                    && UnityEngine.Mathf.Approximately(plans.Draft.cost, plans.DraftCost(training, PlanTier.Solid) - plans.DraftCost(training, PlanTier.Basic))
                    && plans.IsInEffect(plan) && plan.tier == PlanTier.Basic,
                    $"an upgrade costs the difference ({plans.Draft?.cost:0.#} h), and the plan stays in effect at its old tier meanwhile");
                plans.AddStaffHours(officer, 1000f);
                Check(plans.Draft == null && plan.tier == PlanTier.Solid && plans.ActivePlans.Count(p => p.def == training) == 1
                    && UnityEngine.Mathf.Approximately(plan.readinessDays, training.BufferDays),
                    "a finished upgrade raises the same plan, keeping its readiness");
                Check(UnityEngine.Mathf.Approximately(PlanDrillGain(), training.EffectsAt(PlanTier.Solid).drillGainFactor) && StageOf(soldier) == 1,
                    $"the upgraded plan gives its solid numbers (gain x{PlanDrillGain():0.00}, stage {StageOf(soldier)})");
                Check(!plans.CanDraft(training, PlanTier.Solid).Accepted && plans.CanDraft(training, PlanTier.Comprehensive).Accepted,
                    "only a higher tier counts as an upgrade");
                plans.Downgrade(plan, PlanTier.Basic);
                Check(plan.tier == PlanTier.Basic && StageOf(soldier) == 0 && UnityEngine.Mathf.Approximately(PlanDrillGain(), training.EffectsAt(PlanTier.Basic).drillGainFactor),
                    "a downgrade is instant");

                // Readiness drains; below 75% staff work is wanted again.
                float before = plan.readinessDays;
                plans.Upkeep();
                Check(plan.readinessDays < before, "readiness drains with time");
                plan.readinessDays = training.BufferDays * 0.5f;
                Check(plans.WantsStaffWork && !staff.ShouldSkip(officer), "a buffer below 75% asks for staff work");

                // Lapse at 0, back in effect only at the return threshold.
                var alert = new Alert_PlanLapsed();
                plan.readinessDays = 0.001f;
                plans.Upkeep();
                Check(!plan.inEffect && !plans.IsInEffect(plan) && UnityEngine.Mathf.Approximately(DrillRules.GainFactor(soldier), 1f)
                    && plans.PlanFor(training.hediff, soldier) == null, "a plan at 0 readiness lapses: no effect");
                Check(alert.GetReport().active && plans.ActivePlans.Contains(plan), "a lapsed plan keeps its place, and the lapsed alert shows");
                float upkeep = plans.UpkeepPerDay(plan);
                plans.AddStaffHours(officer, planTuning.planReturnDays * 0.5f * upkeep);
                Check(!plan.inEffect, "half refilled, the plan is still lapsed");
                plans.AddStaffHours(officer, planTuning.planReturnDays * 0.6f * upkeep);
                Check(plan.inEffect && !alert.GetReport().active, "refilled to the return threshold, the plan is back in effect");
            }

            if (plans.Slots == 1 && plan != null)
            {
                // Slots full: the next finished draft waits in reserve, and swaps in instantly.
                plans.StartDraft(PMC_DefOf.PMC_Logistics, PlanTier.Solid);
                plans.AddStaffHours(officer, 1000f);
                Check(plans.Reserve?.def == PMC_DefOf.PMC_Logistics && plans.ActivePlans.Count == 1, "with every slot used, a finished draft waits in reserve");
                Check(!plans.CanDraft(PMC_DefOf.PMC_DefensivePosture).Accepted, "no new draft while a plan waits in reserve");
                int baseInterval = PMCGameComponent.CurrentSupplyIntervalTicks;
                plans.SwapReserve(plan);
                Plan logistics = plans.ActivePlan(PMC_DefOf.PMC_Logistics);
                Check(logistics != null && plans.ActivePlan(training) == null && plans.Reserve == null, "swapping the reserve in replaces the plan at once");
                Check(PMCGameComponent.CurrentSupplyIntervalTicks < baseInterval, $"logistics plan brings supply sooner ({baseInterval} to {PMCGameComponent.CurrentSupplyIntervalTicks} ticks)");
                int standingBefore = Standing.Value;
                Standing.Set(10);
                Check(SupplyDrops.StandingFactor > Standing.SupplyFactor + 0.01f,
                    $"logistics plan narrows the loss from poor standing ({Standing.SupplyFactor:0.00} to {SupplyDrops.StandingFactor:0.00})");
                Standing.Set(standingBefore);

                // A second officer adds a slot; losing them shelves the lowest plan, which keeps its place.
                MembershipActions.SetRank(soldier, PMC_DefOf.PMC_SecondLieutenant);
                plans.Recount();
                plans.StartDraft(training);
                plans.AddStaffHours(officer, 1000f);
                plan = plans.ActivePlan(training);
                Check(plans.Slots == 2 && plan != null && plans.ActivePlans.IndexOf(plan) == 1, "a second officer's slot takes the next plan");
                MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Private);
                plans.Upkeep();
                Check(plan != null && plans.IsShelved(plan) && plans.ActivePlans.Count == 2 && !plans.IsInEffect(plan),
                    "losing a slot shelves the lowest plan, which keeps its place");
                plans.Move(1, 0);
                Check(plans.ActivePlans[0] == plan && plans.IsShelved(logistics) && !plans.IsShelved(plan), "reordering decides which plan is funded");
                plans.CancelPlan(logistics);
                Check(plans.ActivePlans.Count == 1 && plans.ActivePlan(PMC_DefOf.PMC_Logistics) == null, "cancelling a plan frees its slot");
            }
            else
            {
                Skip("plans: reserve, swap and shelving (needs a unit with exactly one plan slot)");
            }

            // The other plan types, each put at the top for a moment.
            void WithPlan(PlanDef def, System.Action check, PlanTier tier = PlanTier.Comprehensive)
            {
                Plan temp = plans.AddActiveForTest(def, tier);
                plans.Upkeep();
                check();
                plans.CancelPlan(temp);
            }
            var intelTuning = new ContractTuning();
            WithPlan(PMC_DefOf.PMC_Intelligence, () => Check(ContractGen.BadIntelChance(intelTuning) < intelTuning.badIntelChance && PlanManager.FobWarningDaysOffset() > 0.5f,
                $"an intelligence estimate lowers bad intel ({ContractGen.BadIntelChance(intelTuning):0.00}) and warns earlier (+{PlanManager.FobWarningDaysOffset():0.0} d)"));
            WithPlan(PMC_DefOf.PMC_Personnel, () => Check(PlanManager.RecruitIntervalFactor() < 1f && PlanManager.RecruitMaxSkillOffset() > 0,
                $"personnel requests bring recruits sooner (x{PlanManager.RecruitIntervalFactor():0.00}) and better (+{PlanManager.RecruitMaxSkillOffset()})"));
            Need_Joy joy = soldier.needs?.joy;
            JoyKindDef joyKind = JoyKindDefOf.Meditative;
            float JoyGain()
            {
                joy.CurLevel = 0.2f;
                joy.GainJoy(0.02f, joyKind);
                return joy.CurLevel - 0.2f;
            }
            if (joy == null)
            {
                Skip("morale: the soldier has no recreation need");
            }
            else
            {
                float baseGain = JoyGain();
                WithPlan(PMC_DefOf.PMC_Morale, () =>
                {
                    float planGain = JoyGain();
                    Check(soldier.health.hediffSet.HasHediff(PMC_DefOf.PMC_Morale.hediff) && planGain > baseGain * 1.15f,
                        $"a morale plan makes recreation go further ({baseGain:0.0000} to {planGain:0.0000})");
                });
            }
            ThoughtDef lookedAfter = DefDatabase<ThoughtDef>.GetNamed("PMC_MoraleLookedAfter");
            WithPlan(PMC_DefOf.PMC_Morale, () => Check(lookedAfter.Worker.CurrentState(soldier).Active, "a comprehensive morale plan makes members feel looked after"));
            WithPlan(PMC_DefOf.PMC_Morale, () => Check(!lookedAfter.Worker.CurrentState(soldier).Active, "a solid morale plan gives no mood thought"), PlanTier.Solid);
            WithPlan(PMC_DefOf.PMC_CasualtyCare, () =>
            {
                HediffStage stage = soldier.health.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_CasualtyCare.hediff)?.CurStage;
                Check(stage?.statOffsets?.Any(m => m.stat == StatDefOf.MedicalTendQuality && m.value > 0f) == true
                    && stage.statFactors?.Any(m => m.stat == StatDefOf.InjuryHealingFactor && m.value > 1f) == true,
                    "a comprehensive casualty care plan improves tending and healing");
            });
            WithPlan(PMC_DefOf.PMC_FieldFortification, () => Check(soldier.health.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_FieldFortification.hediff)?.CurStage?.statOffsets
                ?.Any(m => m.stat == StatDefOf.ConstructionSpeed && m.value > 0f) == true, "a field fortification plan speeds construction"));

            // Plans that change what HQ sends.
            float PerMember(ThingDef def) => Entitlement.CurrentLines.Where(l => l.thing == def).Sum(l => l.perMember);
            float Base(ThingDef def) => Entitlement.Lines.Where(l => l.thing == def).Sum(l => l.perMember);
            ThingDef rifleDef = DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle");
            ThingDef smg = DefDatabase<ThingDef>.GetNamed("Gun_HeavySMG");
            ThingDef shotgun = DefDatabase<ThingDef>.GetNamed("Gun_PumpShotgun");
            WithPlan(PMC_DefOf.PMC_Logistics, () =>
            {
                float expected = Base(PMC_DefOf.PMC_ProteinBase) * 1.5f;
                Check(UnityEngine.Mathf.Abs(PerMember(PMC_DefOf.PMC_ProteinBase) - expected) < 0.01f && PerMember(PMC_DefOf.PMC_VegetableBase) > Base(PMC_DefOf.PMC_VegetableBase),
                    $"a comprehensive logistics plan sends more cooking stock ({Base(PMC_DefOf.PMC_ProteinBase)} to {PerMember(PMC_DefOf.PMC_ProteinBase):0.#} protein per member)");
            });
            WithPlan(PMC_DefOf.PMC_Logistics, () => Check(UnityEngine.Mathf.Approximately(PerMember(PMC_DefOf.PMC_ProteinBase), Base(PMC_DefOf.PMC_ProteinBase)),
                "a basic logistics plan leaves the ration scale alone"), PlanTier.Basic);
            WithPlan(PMC_DefOf.PMC_StormUnit, () =>
            {
                float share = PMC_DefOf.PMC_StormUnit.EffectsAt(PlanTier.Comprehensive).supplyExtras[0].perMember;
                Check(PerMember(rifleDef) < Base(rifleDef) && UnityEngine.Mathf.Abs(PerMember(smg) - share) < 0.01f && UnityEngine.Mathf.Abs(PerMember(shotgun) - share) < 0.01f,
                    $"a storm unit loadout swaps rifles for SMGs and shotguns (rifles {PerMember(rifleDef):0.00}, SMGs {PerMember(smg):0.00}, shotguns {PerMember(shotgun):0.00} per member)");
                if (Entitlement.CombatExtendedActive)
                {
                    ThingDef smgAmmo = Entitlement.CEAmmoFor(smg), shellAmmo = Entitlement.CEAmmoFor(shotgun);
                    Check(smgAmmo != null && shellAmmo != null && PerMember(smgAmmo) > 0f && PerMember(shellAmmo) > 0f
                            && smgAmmo.HasComp(typeof(CompIssued)) && shellAmmo.HasComp(typeof(CompIssued)),
                        $"CE: the storm loadout brings its own ammo, issued ({smgAmmo?.defName}, {shellAmmo?.defName})");
                }
            });
            Check(PerMember(smg) == 0f && UnityEngine.Mathf.Approximately(PerMember(rifleDef), Base(rifleDef)), "with the plan gone, supply is back to standard");

            Need_Drill officerDrill = DrillRules.NeedOf(officer);
            if (officerDrill != null)
            {
                officerDrill.Target = SavedTarget;
                DrillRules.SetLevel(officer, SavedLevel);
            }
        }

        /// <summary>Spawns a building where its whole footprint and interaction cell are clear.</summary>
        private static Thing SpawnBuilding(ThingDef def, IntVec3 center, Map map)
        {
            bool Clear(IntVec3 c) => c.InBounds(map) && c.Standable(map) && c.GetFirstBuilding(map) == null && c.GetFirstItem(map) == null && c.GetFirstPawn(map) == null;
            bool Fits(IntVec3 root)
            {
                foreach (IntVec3 c in GenAdj.OccupiedRect(root, Rot4.North, def.size))
                    if (!Clear(c))
                        return false;
                IntVec3 standCell = def.hasInteractionCell ? ThingUtility.InteractionCellWhenAt(def, root, Rot4.North, map) : root;
                if (def.hasInteractionCell && !Clear(standCell))
                    return false;
                // Reachable from where the test pawns stand, so placement never makes a check flaky.
                return map.reachability.CanReach(center, standCell, PathEndMode.OnCell, TraverseParms.For(TraverseMode.PassDoors));
            }
            if (!CellFinder.TryFindRandomCellNear(center, map, 15, Fits, out IntVec3 cell))
                return null;
            Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            thing.SetFaction(Faction.OfPlayer);
            return GenSpawn.Spawn(thing, cell, map, Rot4.North);
        }

        private static Thing SpawnNear(ThingDef def, IntVec3 center, Map map)
        {
            if (!CellFinder.TryFindRandomCellNear(center, map, 10, c => c.Standable(map) && !c.Roofed(map) && c.GetFirstBuilding(map) == null && c.GetFirstItem(map) == null, out IntVec3 cell))
                return null;
            Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            thing.SetFaction(Faction.OfPlayer);
            return GenSpawn.Spawn(thing, cell, map);
        }
    }
}
