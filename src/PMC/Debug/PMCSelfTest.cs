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
    public static class PMCSelfTest
    {
        private const string SaveName = "PMC_SelfTest";

        private static int passed;
        private static int failed;
        private static int skipped;

        // Survive the reload (statics live as long as the process).
        private static bool awaitingLoadCheck;
        private static string officerId;
        private static string dischargedId;
        private static string tableId;
        private static int redeployQuestId = -1;
        private static int redeployShips;
        private static int employerId = -1;
        private static int rivalId = -1;
        private static int qmRestockTick = -1;
        private const float SavedTarget = 0.42f;
        private const float SavedLevel = 0.33f;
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
                Check(ServiceContract.Signed && employer != null && companies.Count == 1 && companies[0] == employer,
                    $"migration: the single company became the employer ({companies.Count} companies, employer {employer?.Name})");
                Check(employer?.color != null && CompanyColors.Palette.Any(c => c.IndistinguishableFrom(employer.color.Value)), "migration: the employer got a palette color");
                Check(employer != null && employer.RelationKindWith(Faction.OfPlayer) == FactionRelationKind.Ally && employer.allowRoyalFavorRewards,
                    "migration: the employer is still allied and pays Performance");
                Check(PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(Membership.IsMember), "migration: members kept their ranks");
                Check(SupplyDrops.UniformColor.IndistinguishableFrom(employer?.Color ?? UnityEngine.Color.clear), "migration: issued uniforms take the employer's color");
                Quartermaster.EnsureAll();
                Check(Find.Maps.Where(m => m.IsPlayerHome).All(m => Quartermaster.ShipOver(m)?.Faction == employer), "migration: the quartermaster arrives over every home map");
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
            Finish();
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
            Thing issued = Find.AnyPlayerHomeMap.listerThings.ThingsOfDef(PMC_DefOf.PMC_Ration).FirstOrDefault();
            Check(issued != null && CompIssued.IsIssued(issued), "after load: issued marker persisted");

            Need_Drill drill = DrillRules.NeedOf(officer);
            Check(drill != null && UnityEngine.Mathf.Abs(drill.Target - SavedTarget) < 0.001f && UnityEngine.Mathf.Abs(drill.CurLevel - SavedLevel) < 0.01f,
                $"after load: Drill level and target persisted ({drill?.CurLevel:0.00} / {drill?.Target:0.00})");
            Plan training = comp.Plans.ActivePlan(PMC_DefOf.PMC_TrainingPlan);
            Check(training != null && training.backer == officer, "after load: active plan and its backer persisted");
            var table = Find.AnyPlayerHomeMap.listerBuildings.allBuildingsColonist.FirstOrDefault(b => b.ThingID == tableId) as Building_OperationsTable;
            Check(table != null && table.orderedPlan == PMC_DefOf.PMC_DefensivePosture && UnityEngine.Mathf.Approximately(table.progress, 100f),
                "after load: plan order and progress persisted");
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
        }

        private static void CheckScenarioStart()
        {
            Map map = Find.AnyPlayerHomeMap;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
                MembershipActions.DischargeDishonorable(p);
            int flagpoles = map.listerBuildings.AllBuildingsColonistOfDef(PMC_DefOf.PMC_Flagpole).Count;
            new ScenPart_PMCUnit().PostGameStart();
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
            int officers = colonists.Count(Membership.IsOfficer);
            int enlistable = colonists.Count(p => Membership.IsSoldier(p) || Membership.IsOfficer(p));
            Check(officers == 1, $"scenario start: exactly one officer ({officers})");
            Check(enlistable >= 2, $"scenario start: the rest enlisted ({enlistable - officers} soldiers)");
            Check(map.listerBuildings.AllBuildingsColonistOfDef(PMC_DefOf.PMC_Flagpole).Count == flagpoles + 1, "scenario start: unit colors placed");
            Check(!map.listerBuildings.allBuildingsColonist.Any(b => b.def.defName == "PMC_SupplyBeacon"), "scenario start: no old supply beacon placed");
            Check(ServiceContract.Signed, "scenario start: under contract");
            Check(Find.LetterStack.LettersListForReading.Any(l => l.Label == "PMC_WelcomeLabel".Translate()), "scenario start: standing orders letter sent");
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
            stock.TryGetValue(PMC_DefOf.PMC_Ration, out int rations);
            Check(rations >= 20, $"rations authorized for 2 members are on the map ({rations})");
            Thing anyIssued = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_Ration).FirstOrDefault(CompIssued.IsIssued);
            Check(anyIssued != null && PMC_DefOf.PMC_AllowIssued.Worker.Matches(anyIssued), "issued filter matches issued items");
            if (follower.outfits != null)
            {
                Thing issuedVest = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("Apparel_FlakVest")).FirstOrDefault(CompIssued.IsIssued);
                Check(issuedVest != null && !follower.outfits.CurrentApparelPolicy.filter.Allows(issuedVest), "follower apparel policy refuses issued kit");
            }

            Thing issuedShirt = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("Apparel_CollarShirt")).FirstOrDefault(CompIssued.IsIssued);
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
                contract.End(QuestEndOutcome.InvalidPreAcceptance, sendLetter: false);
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
            RunRedeployment(officer, follower, map);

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
            Thing ration = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_Ration).FirstOrDefault(CompIssued.IsIssued);
            ration?.Destroy();
            int skipped = comp.RunScheduledDrop(instant: true);
            Check(skipped == 0 && !comp.NextDropLost && comp.TicksUntilSupply > 0, "the lost drop is skipped and the next one scheduled");
            int madeUp = comp.RunScheduledDrop(instant: true);
            Check(ration == null || madeUp > 0, $"the drop after makes up the shortfall ({madeUp} items)");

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
            offer.Accept(negotiator);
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
            Check(ContractTarget.Rival == null, "the rival target is cleared after generation");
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
                    aimed += ContractTarget.Rival != null ? 1 : 0;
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
            List<ThingDef> wares = stock.Where(t => t.def != scrip).Select(t => t.GetInnerIfMinified().def).ToList();
            Check(Scrip.CountIn(stock) >= 4000 && !stock.Any(t => t.def == ThingDefOf.Silver), $"the quartermaster holds a scrip float and no silver ({Scrip.CountIn(stock)})");
            Check(wares.Count > 0 && wares.All(d => StockGenerator_TechBand.EffectiveTechLevel(d) >= TechLevel.Industrial && StockGenerator_TechBand.EffectiveTechLevel(d) <= TechLevel.Spacer),
                $"its wares are all industrial to spacer ({wares.Count} lines)");
            Check(wares.Any(d => d.IsRangedWeapon) && wares.Any(d => d.IsApparel), "it stocks guns and armor");
            List<Thing> turrets = stock.Where(t => t.GetInnerIfMinified().def.building?.IsTurret == true).ToList();
            Check(turrets.All(t => t is MinifiedThing), $"its turrets come packed ({turrets.Count})");
            Check(PMC_DefOf.PMC_Quartermaster.WillTrade(DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle")) && !PMC_DefOf.PMC_Quartermaster.WillTrade(ThingDefOf.Steel),
                "it buys rifles but not steel");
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

                fob.Accept(officer);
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
                hold.Accept(officer);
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
                hold2.Accept(officer);
                string held = hold2.PartsListForReading.OfType<QuestPart_PMCStopSiteRaids>().FirstOrDefault()?.inSignal;
                Find.SignalManager.SendSignal(new Signal(held ?? "none"));
                Check(hold2.State == QuestState.EndedSuccess, "holding until relief wins the Hold Position contract");
            }


            // ---- Patrol ----
            Quest patrol = Contracts.Generate(PMC_DefOf.PMC_Patrol);
            Check(patrol != null, "Patrol can be offered");
            if (patrol != null)
            {
                List<Site> waypoints = patrol.PartsListForReading.OfType<QuestPart_SpawnWorldObject>().Select(p => p.worldObject).OfType<Site>().ToList();
                var split = patrol.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().FirstOrDefault();
                Check(waypoints.Count >= 2 && waypoints.Count <= 3 && waypoints.All(s => s.parts.Any(p => p.def == PMC_DefOf.PMC_PatrolWaypoint)),
                    $"Patrol lays out 2-3 waypoints ({waypoints.Count})");
                Check(waypoints.Any(s => s.parts.Count > 1), "at least one waypoint holds a threat");
                Check(split != null && split.recordSignals.Count == waypoints.Count, "every waypoint sweep records who took part");
                string text = patrol.description.ToString();
                Check(!text.NullOrEmpty() && !text.Contains("ERR") && !text.Contains("["), "Patrol description resolves");

                patrol.Accept(officer);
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
                deployment.Accept(officer);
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
                var table = SpawnNear(PMC_DefOf.PMC_OperationsTable, officer.Position, map) as Building_OperationsTable;
                bool anyContract = OperationOrder.EligibleQuests().Any();
                Check(table != null && table.CanOrder(PMC_DefOf.PMC_OperationOrder).Accepted == anyContract, $"an operation order needs an accepted contract (any now: {anyContract})");
                operation.Accept(officer);
                Check(OperationOrder.Eligible(operation) && OperationOrder.ContractMaps(operation).Contains(map.Parent),
                    "an accepted Defend the FOB contract is eligible, and its ground is the base");
                if (table != null)
                {
                    Check(table.CanOrder(PMC_DefOf.PMC_OperationOrder).Accepted, "an operation order can be ordered for it");
                    table.Order(PMC_DefOf.PMC_OperationOrder, operation);
                    table.DoDraftWork(officer, PMC_DefOf.PMC_OperationOrder.workAmount);
                }
                PlanManager plans = PlanManager.Current;
                Plan order = plans.ActivePlan(PMC_DefOf.PMC_OperationOrder);
                Check(order != null && order.quest == operation && order.backer == officer, "drafting binds the operation order to its contract");
                plans.Upkeep();
                Check(PlanManager.Applies(order, officer) && officer.health.hediffSet.HasHediff(PMC_DefOf.PMC_OperationOrder.hediff)
                    && !follower.health.hediffSet.HasHediff(PMC_DefOf.PMC_OperationOrder.hediff), "the order reaches members on the contract's ground");

                Quest elsewhere = Contracts.Generate(PMC_DefOf.PMC_HoldPosition);
                if (elsewhere != null)
                {
                    elsewhere.Accept(officer);
                    var remote = new Plan { def = PMC_DefOf.PMC_OperationOrder, quest = elsewhere };
                    Check(!PlanManager.Applies(remote, officer), "an order for a distant position does nothing at the base");
                    elsewhere.End(QuestEndOutcome.Unknown, sendLetter: false);
                }

                operation.End(QuestEndOutcome.Unknown, sendLetter: false);
                plans.Upkeep();
                Check(plans.ActivePlan(PMC_DefOf.PMC_OperationOrder) == null, "the order stands down when its contract ends");
                table?.Destroy();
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
                Check(ignored.State == QuestState.EndedOfferExpired && Standing.Value == 100 - tuning.refusePenalty
                    && redeploy.PendingOrder == null && redeploy.NextOrderTick > Find.TickManager.TicksGame,
                    $"ignoring the order costs standing and HQ schedules the next ({Standing.Value})");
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
                met.Accept(officer);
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
                shuttled.Accept(officer);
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
            Check(soldier.royalty.GetPermitPoints(pmc) == 0, $"enlisted ranks give no permit points ({soldier.royalty.GetPermitPoints(pmc)})");
            Check(officer.royalty.GetPermitPoints(pmc) == 2, $"a 2Lt has two permit points ({officer.royalty.GetPermitPoints(pmc)})");
            Check(follower.royalty.GetPermitPoints(pmc) == 0, "a follower has no company permit points");
            Check(DefDatabase<RoyalTitlePermitDef>.AllDefs.Where(p => p.faction == PMC_DefOf.PMC_Company).All(p => Membership.IsOfficerRank(p.minTitle)),
                "every company permit opens at an officer rank");
            Check(!PMC_DefOf.PMC_EmergencySupplies.AvailableForPawn(soldier, pmc), "a private has no permit to take");
            Check(PMC_DefOf.PMC_EmergencySupplies.AvailableForPawn(officer, pmc) && !PMC_DefOf.PMC_FireMission.AvailableForPawn(officer, pmc),
                "a 2Lt may take emergency supplies but not a fire mission");
            Check(!PMC_DefOf.PMC_ReinforcementVeterans.AvailableForPawn(officer, pmc), "veteran section needs a captain and the squad permit");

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
            Check(!command.Overstretched, "acting command keeps the unit from overstretch");
            int actingHeadcount = SupplyDrops.Headcount(new List<Map> { map })[map];
            Check(actingHeadcount == 1, $"HQ supplies the acting commander ({actingHeadcount} counted)");

            // ---- overstretch ----
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Private);
            command.Update();
            Check(command.ActingCommander == null && command.Overstretched && !command.Understrength,
                $"a private does not take acting command; the unit is overstretched ({Capacity.Used()}/{Capacity.Total()})");
            command.BackdateOverstretch((int)(tuning.overstretchGraceDays * GenDate.TicksPerDay) + 1);
            command.Update();
            Check(command.Understrength, "overstretch past the grace period is understrength");
            Check(UnityEngine.Mathf.Approximately(DrillRules.DrainFactor(soldier), tuning.understrengthDrillDrainFactor)
                && UnityEngine.Mathf.Approximately(CommandState.PlanFactor, tuning.understrengthPlanFactor),
                $"understrength speeds Drill drain and weakens plans ({DrillRules.DrainFactor(soldier):0.00}, {CommandState.PlanFactor:0.00})");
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
            int before = Capacity.Total();
            bool done = MembershipActions.Commission(soldier);
            Check(done && Membership.RankOf(soldier) == PMC_DefOf.PMC_SecondLieutenant && soldier.royalty.GetFavor(pmc) == 3,
                $"commission makes a 2Lt and spends exactly its cost ({Membership.RankOf(soldier)?.defName}, {soldier.royalty.GetFavor(pmc)} left)");
            Check(Capacity.Total() == before + Capacity.CommandPoints(soldier), $"a new officer adds command slots ({before} to {Capacity.Total()})");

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
            foreach (string shelved in new[] { "PMC_ObstacleCourse", "PMC_SupplyBeacon" })
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamed(shelved);
                Check(def.designationCategory == null && def.tradeability == Tradeability.None, $"{shelved} is shelved: not buildable or tradeable");
            }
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
            Check(PlanManager.PlanSlots(officer) == 1 && PlanManager.PlanSlots(soldier) == 0, "2Lt backs one plan, soldiers none");
            var table = SpawnBuilding(PMC_DefOf.PMC_OperationsTable, officer.Position, map) as Building_OperationsTable;
            Check(table != null, "operations table placed");
            if (table == null)
                return;
            Check(table.CanOrder(PMC_DefOf.PMC_TrainingPlan).Accepted, "a plan can be ordered");
            table.Order(PMC_DefOf.PMC_TrainingPlan);
            Check(!table.CanOrder(PMC_DefOf.PMC_TrainingPlan).Accepted, "only one order per plan type");
            var draft = (WorkGiver_DraftPlan)DefDatabase<WorkGiverDef>.GetNamed("PMC_DraftPlan").Worker;
            bool skip = draft.ShouldSkip(officer), hasJob = draft.HasJobOnThing(officer, table);
            Check(!skip && hasJob, $"officer takes the drafting job (skip {skip}, job {hasJob}, reserve {officer.CanReserve(table)}, " +
                $"spot {officer.CanReserveSittableOrSpot(table.InteractionCell)}, reach {officer.CanReach(table, Verse.AI.PathEndMode.InteractionCell, Danger.Deadly)}, " +
                $"officer job {officer.CurJobDef?.defName}, reserved by {map.reservationManager.FirstRespectedReserver(table, officer)?.LabelShort ?? "none"})");
            Check(draft.ShouldSkip(soldier) || !draft.HasJobOnThing(soldier, table), "soldiers never draft plans");
            table.DoDraftWork(officer, PMC_DefOf.PMC_TrainingPlan.workAmount);
            Plan plan = plans.ActivePlan(PMC_DefOf.PMC_TrainingPlan);
            Check(plan != null && plan.backer == officer && table.orderedPlan == null, "finished draft starts the plan with its backer");
            Check(!plans.HasFreePlanSlot(officer) && draft.ShouldSkip(officer), "backer's plan slot is used");
            plans.Upkeep();
            Check(soldier.health.hediffSet.HasHediff(PMC_DefOf.PMC_TrainingPlan.hediff) && officer.health.hediffSet.HasHediff(PMC_DefOf.PMC_TrainingPlan.hediff)
                && !follower.health.hediffSet.HasHediff(PMC_DefOf.PMC_TrainingPlan.hediff), "plan effect reaches members only");
            Check(DrillRules.GainFactor(soldier) > 1f && DrillRules.DrainFactor(soldier) < 1f,
                $"training plan speeds Drill ({DrillRules.GainFactor(soldier):0.00} gain, {DrillRules.DrainFactor(soldier):0.00} drain)");
            if (plan != null)
            {
                plan.lastReviewTick = Find.TickManager.TicksGame - plan.def.ReviewIntervalTicks - GenDate.TicksPerDay;
                Check(plan.Strength < plan.quality && plan.Strength > 0f, $"overdue review weakens the plan ({plan.quality:0.00} to {plan.Strength:0.00})");
                var review = (WorkGiver_ReviewPlan)DefDatabase<WorkGiverDef>.GetNamed("PMC_ReviewPlan").Worker;
                Check(!review.ShouldSkip(officer), "backer is asked to review");
                var alert = new Alert_PlanReviewOverdue();
                bool alertWhileOverdue = alert.GetReport().active;
                plans.Review(officer);
                Check(UnityEngine.Mathf.Approximately(plan.Strength, plan.quality), "review restores the plan");
                Check(alertWhileOverdue && !alert.GetReport().active, "overdue-review alert shows until the plan is reviewed");
            }

            // A Logistics plan shortens the supply interval; demoting its backer ends it.
            int baseInterval = PMCGameComponent.CurrentSupplyIntervalTicks;
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_SecondLieutenant);
            plans.Start(PMC_DefOf.PMC_Logistics, soldier);
            Check(PMCGameComponent.CurrentSupplyIntervalTicks < baseInterval, $"logistics plan brings supply sooner ({baseInterval} to {PMCGameComponent.CurrentSupplyIntervalTicks} ticks)");
            MembershipActions.SetRank(soldier, PMC_DefOf.PMC_Private);
            plans.Upkeep();
            Check(plans.ActivePlan(PMC_DefOf.PMC_Logistics) == null, "plan ends when its backer is no longer an officer");

            // State for the save/load check.
            table.Order(PMC_DefOf.PMC_DefensivePosture);
            table.progress = 100f;
            tableId = table.ThingID;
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
