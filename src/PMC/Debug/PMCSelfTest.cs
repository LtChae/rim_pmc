using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Development self-test. Runs once after a new game starts when the environment variable PMC_SELFTEST=1 is set
    /// (or from Debug actions → Rim PMC). It changes the current colony, so use it only on throwaway test maps.
    /// Results go to the log as "[PMC selftest] PASS/FAIL ...".
    /// </summary>
    public static class PMCSelfTest
    {
        private static int passed;
        private static int failed;

        public static bool RequestedByEnvironment => Environment.GetEnvironmentVariable("PMC_SELFTEST") == "1";

        public static void Run()
        {
            passed = 0;
            failed = 0;
            Log.Message("[PMC selftest] starting");
            try
            {
                RunAll();
            }
            catch (Exception e)
            {
                Fail("exception: " + e);
            }
            Log.Message($"[PMC selftest] done: {passed} passed, {failed} failed");
        }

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

        private static void RunAll()
        {
            Faction pmc = PMCFaction.Faction;
            Check(pmc != null, "company faction exists");
            if (pmc == null)
                return;
            Faction player = Faction.OfPlayer;
            Check(pmc.GoodwillWith(player) == 100 && pmc.RelationKindWith(player) == FactionRelationKind.Ally, "company starts allied at 100");
            pmc.TryAffectGoodwillWith(player, -50, canSendMessage: false, canSendHostilityLetter: false);
            Check(pmc.GoodwillWith(player) == 100, "goodwill with the company cannot drop");
            Check(pmc.def.RoyalTitlesAwardableInSeniorityOrderForReading.Count == 9, "ladder has 9 awardable ranks");

            Map map = Find.AnyPlayerHomeMap;
            List<Pawn> candidates = map.mapPawns.FreeColonistsSpawned
                .Where(p => p.royalty != null && p.DevelopmentalStage.Adult() && !p.WorkTagIsDisabled(WorkTags.Violent))
                .ToList();
            // Start from a clean slate: quicktest colonists may carry titles from other mods' scenarios.
            foreach (Pawn p in candidates)
                MembershipActions.DischargeDishonorable(p);
            Check(candidates.Count >= 3, $"at least 3 adult violent colonists ({candidates.Count})");
            if (candidates.Count < 3)
                return;
            Pawn officer = candidates[0], soldier = candidates[1], follower = candidates[2];

            // ---- membership and capacity ----
            Check(Membership.IsFollower(soldier) && Membership.CanEnlist(soldier).Accepted, "colonist starts as an enlistable follower");
            Check(!Capacity.HasFreeSlot(), "no command slots without officers");
            MembershipActions.SetRank(officer, PMC_DefOf.PMC_SecondLieutenant);
            Check(Membership.IsOfficer(officer) && Capacity.Total() == 3, $"2Lt provides 3 slots ({Capacity.Total()})");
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
            Check(!soldier.royalty.CanUpdateTitle(pmc), "SgtMaj cannot update into the officer track");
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
            Check(!QuestUtility.CanPawnAcceptQuest(follower, quest), "follower cannot accept a quest paying Performance");
            Check(QuestUtility.CanPawnAcceptQuest(soldier, quest), "member can accept a quest paying Performance");

            // ---- rituals ----
            Ideo ideo = officer.Ideo ?? player.ideos?.PrimaryIdeo;
            Check(ideo?.GetPrecept(DefDatabase<PreceptDef>.GetNamed("PMC_Enlistment")) != null, "enlistment ritual precept present in the colony ideo");
            Check(ideo?.GetPrecept(DefDatabase<PreceptDef>.GetNamed("PMC_PromotionParade")) != null, "promotion ritual precept present in the colony ideo");
            Thing flagpole = SpawnNear(PMC_DefOf.PMC_Flagpole, officer.Position, map);
            int ritualGizmos = flagpole?.GetGizmos().OfType<Command_Ritual>().Count() ?? 0;
            Check(ritualGizmos >= 2, $"flagpole offers both ritual gizmos ({ritualGizmos})");
            var officerRole = new RitualRole_PMCOfficer { id = "officer" };
            Check(officerRole.AppliesToPawn(officer, out _, flagpole) && !officerRole.AppliesToPawn(soldier, out _, flagpole), "only officers can preside");
            var enlistRole = new RitualRole_EnlistCandidate { id = "candidate" };
            Check(enlistRole.AppliesToPawn(follower, out _, flagpole) && !enlistRole.AppliesToPawn(soldier, out _, flagpole), "only followers can be enlistment candidates");

            // ---- supply ----
            Thing beacon = SpawnNear(PMC_DefOf.PMC_SupplyBeacon, officer.Position, map);
            Check(beacon != null && SupplyDrops.Beacon(map) != null, "supply beacon found");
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

            // ---- automatic discharges ----
            soldier.guest.SetGuestStatus(player, GuestStatus.Slave);
            Check(Membership.RankOf(soldier) == null, "enslaved member is discharged");
        }

        private static Thing SpawnNear(ThingDef def, IntVec3 center, Map map)
        {
            if (!CellFinder.TryFindRandomCellNear(center, map, 10, c => c.Standable(map) && !c.Roofed(map) && c.GetFirstBuilding(map) == null && c.GetFirstItem(map) == null, out IntVec3 cell))
                return null;
            Thing thing = ThingMaker.MakeThing(def);
            thing.SetFaction(Faction.OfPlayer);
            return GenSpawn.Spawn(thing, cell, map);
        }
    }
}
