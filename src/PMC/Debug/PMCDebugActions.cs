using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Dev-mode tools under Debug actions → Rim PMC.</summary>
    public static class PMCDebugActions
    {
        private const string Category = "Rim PMC";

        [DebugAction(Category, "Enlist (reinstate if stored)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Enlist(Pawn p)
        {
            AcceptanceReport report = Membership.CanEnlist(p);
            if (!report.Accepted)
            {
                Messages.Message(report.Reason ?? "cannot enlist", MessageTypeDefOf.RejectInput, false);
                return;
            }
            MembershipActions.Enlist(p);
        }

        [DebugAction(Category, "Make officer (2Lt)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void MakeOfficer(Pawn p)
        {
            if (p.royalty != null && p.Faction == Faction.OfPlayer)
                MembershipActions.SetRank(p, PMC_DefOf.PMC_SecondLieutenant);
        }

        [DebugAction(Category, "Promote one rank", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Promote(Pawn p)
        {
            if (!MembershipActions.Promote(p))
                Messages.Message("not promotable (no next rank, gate, or not enough Performance)", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "+10 Performance", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void AddPerformance(Pawn p)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc != null && p.royalty != null)
                p.royalty.GainFavor(pmc, 10);
        }

        [DebugAction(Category, "-5 Performance", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RemovePerformance(Pawn p)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc != null && p.royalty != null)
                p.royalty.GainFavor(pmc, -5);
        }

        [DebugAction(Category, "Discharge (honorable)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DischargeHonorable(Pawn p) => MembershipActions.DischargeHonorable(p);

        [DebugAction(Category, "Discharge (dishonorable)", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DischargeDishonorable(Pawn p) => MembershipActions.DischargeDishonorable(p);

        [DebugAction(Category, "Drill +25%", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DrillUp(Pawn p) => DrillRules.SetLevel(p, DrillRules.Level(p) + 0.25f);

        [DebugAction(Category, "Drill -25%", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DrillDown(Pawn p) => DrillRules.SetLevel(p, DrillRules.Level(p) - 0.25f);

        [DebugAction(Category, "Fill plan readiness and finish draft", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void FillPlans()
        {
            PlanManager manager = PlanManager.Current;
            Pawn worker = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Find(PlanManager.CanDoStaffWork);
            if (manager == null || worker == null)
            {
                Messages.Message("no officer or acting commander to do the work", MessageTypeDefOf.RejectInput, false);
                return;
            }
            manager.AddStaffHours(worker, 10000f);
            manager.Upkeep();
        }

        [DebugAction(Category, "Drain plan readiness to 0", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DrainPlans()
        {
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return;
            foreach (Plan plan in manager.ActivePlans)
                plan.readinessDays = 0f;
            manager.Upkeep();
        }

        [DebugAction(Category, "Log plans", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogPlans()
        {
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return;
            Log.Message($"[PMC] plans: unit size {manager.UnitSize}, slots {manager.Slots}, produced {manager.ProducedPerDay():0.0}/day, upkeep {manager.TotalUpkeepPerDay():0.0}/day");
            foreach (Plan plan in manager.ActivePlans)
                Log.Message($"[PMC]   {plan.Label}: {plan.tier}, readiness {plan.readinessDays:0.00}d, in effect {plan.inEffect}, shelved {manager.IsShelved(plan)}");
            if (manager.Draft != null)
                Log.Message($"[PMC]   drafting {manager.Draft.Label}: {manager.Draft.progress:0.0} / {manager.Draft.cost:0.0} h");
            if (manager.Reserve != null)
                Log.Message($"[PMC]   reserve {manager.Reserve.Label}");
        }

        [DebugAction(Category, "Run self-test (changes this colony!)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SelfTest() => PMCSelfTest.Run(saveAndReload: false);

        [DebugAction(Category, "Offer contract now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferContract()
        {
            if (Contracts.TryOffer() == null)
                Messages.Message("no contract could be generated right now (see log with verbose logging)", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Offer Defend the FOB", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferDefendFOB() => OfferSpecific(PMC_DefOf.PMC_DefendFOB);

        [DebugAction(Category, "Offer Hold Position", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferHoldPosition() => OfferSpecific(PMC_DefOf.PMC_HoldPosition);

        [DebugAction(Category, "Offer Patrol", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferPatrol() => OfferSpecific(PMC_DefOf.PMC_Patrol);

        [DebugAction(Category, "Offer Deployment", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferDeployment() => OfferSpecific(PMC_DefOf.PMC_Deployment);

        [DebugAction(Category, "Offer contract against a rival", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferRivalContract()
        {
            Faction rival = PMCFaction.All.FirstOrDefault(ContractTarget.IsTargetable);
            if (rival == null)
            {
                Messages.Message("no rival company hostile to the colony", MessageTypeDefOf.RejectInput, false);
                return;
            }
            foreach (QuestScriptDef script in new[] { PMC_DefOf.PMC_DefendFOB, PMC_DefOf.PMC_HoldPosition, PMC_DefOf.PMC_Patrol })
            {
                if (Contracts.Generate(script, sendLetter: true, rival: rival) != null)
                    return;
            }
            Messages.Message("no rival contract can run right now", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Add rival company", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void AddRivalCompany()
        {
            FactionGenerator.CreateFactionAndAddToManager(PMC_DefOf.PMC_Company);
            RivalRelations.EnforceLocked();
            Find.GoodwillSituationManager?.RecalculateAll(canSendHostilityChangedLetter: false);
            LogCompanies();
        }

        [DebugAction(Category, "Log companies", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogCompanies()
        {
            Faction player = Faction.OfPlayer;
            foreach (Faction company in PMCFaction.All)
            {
                string role = PMCFaction.IsEmployer(company) ? "employer" : PMCFaction.IsRival(company) ? "rival" : "company";
                Log.Message($"[PMC] {company.Name} ({role}): color {company.Color}, {company.RelationKindWith(player)} at {company.GoodwillWith(player)}");
            }
        }

        [DebugAction(Category, "Issue redeployment order", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void IssueRedeployment()
        {
            if (Redeployment.Current?.Offer() == null)
                Messages.Message("no redeployment order could be generated (see log with verbose logging)", MessageTypeDefOf.RejectInput, false);
        }

        // ---------------- campaigns ----------------

        [DebugAction(Category, "Campaign: open now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignOpen()
        {
            if (CampaignManager.Current?.DebugOpenNow() != true)
                Messages.Message("no faction qualifies as a campaign target", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Campaign: +5 intel to pool", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignAddIntel() => CampaignManager.Current?.AddIntel(5);

        [DebugAction(Category, "Campaign: spawn 5 intel", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignSpawnIntel()
        {
            Thing intel = ThingMaker.MakeThing(PMC_DefOf.PMC_Intel);
            intel.stackCount = 5;
            GenPlace.TryPlaceThing(intel, UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
        }

        [DebugAction(Category, "Campaign: unlock next stage", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignUnlock()
        {
            CampaignManager manager = CampaignManager.Current;
            if (manager == null || !manager.InCampaign)
                return;
            manager.AddIntel(System.Math.Max(0, manager.CurrentCost - manager.Pool));
        }

        [DebugAction(Category, "Campaign: win current stage", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignWinStage() => CampaignManager.Current?.DebugWinStage();

        [DebugAction(Category, "Campaign: retarget", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignRetarget()
        {
            if (CampaignManager.Current?.Retarget() != true)
                Messages.Message("no other faction qualifies", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Campaign: offer Rotating Out", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignOfferRotation()
        {
            if (CampaignManager.Current?.OfferRotation() == null)
                Messages.Message("Rotating Out can't run right now", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Campaign: log state", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CampaignLog() => Log.Message("[PMC] " + CampaignManager.Current);

        private static void OfferSpecific(QuestScriptDef script)
        {
            if (Contracts.Generate(script, sendLetter: true) == null)
                Messages.Message($"{script.defName} can't run right now (see log with verbose logging)", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Supply drop now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SupplyDropNow()
        {
            int count = SupplyDrops.DeliverAll();
            if (count == 0)
                Messages.Message("no shortfall, no beacon, or no members", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Toggle forced bad intel", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ToggleBadIntel()
        {
            ContractGen.ForceBadIntel = ContractGen.ForceBadIntel == true ? (bool?)null : true;
            Messages.Message(ContractGen.ForceBadIntel == true ? "every new contract now has bad intel" : "bad intel is random again",
                MessageTypeDefOf.NeutralEvent, false);
        }

        [DebugAction(Category, "Give 1000 scrip", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GiveScrip()
        {
            foreach (Thing stack in Scrip.MakeStacks(1000))
                GenPlace.TryPlaceThing(stack, UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
        }

        [DebugAction(Category, "Quartermaster: ensure in orbit", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void EnsureQuartermaster()
        {
            Quartermaster.EnsureAll();
            if (Quartermaster.ShipOver(Find.CurrentMap) == null)
                Messages.Message("no quartermaster: not under contract, or not a home map", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Quartermaster: restock now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RestockQuartermaster() => Quartermaster.ShipOver(Find.CurrentMap)?.Restock();

        [DebugAction(Category, "Log capacity", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogCapacity()
        {
            CommandState command = CommandState.Current;
            Log.Message($"[PMC] capacity {Capacity.Used()}/{Capacity.Total()}, acting commander {command?.ActingCommander?.LabelShort ?? "none"}, " +
                        $"overstretched {command?.Overstretched} (understrength {command?.Understrength}), standing {Standing.Value}, " +
                        $"replacement due {command?.ReplacementDueTick}, pending {command?.PendingReplacement?.State.ToString() ?? "none"}, " +
                        $"next supply in {PMCGameComponent.Instance?.TicksUntilSupply.ToStringTicksToPeriod()}");
        }

        [DebugAction(Category, "Offer replacement officer now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferReplacementOfficer()
        {
            if (Replacements.OfferReplacementOfficer() == null)
                Messages.Message("could not generate the offer (see log with verbose logging)", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Sign service contract now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SignContract()
        {
            Faction company = PMCFaction.Faction;
            if (!ServiceContract.Sign(Find.CurrentMap, company, sendFoundingOfficer: true))
                Messages.Message("could not sign: " + ServiceContract.CanSign(company).Reason, MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Offer service contract now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferServiceContract()
        {
            if (ServiceContract.Current?.Offer() == null)
                Messages.Message("could not generate the offer (see log with verbose logging)", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Log contract state", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogContract()
        {
            Faction pmc = PMCFaction.Faction;
            Log.Message($"[PMC] {ServiceContract.Current}; company {pmc?.RelationKindWith(Faction.OfPlayer)} at {pmc?.GoodwillWith(Faction.OfPlayer)}");
        }

        [DebugAction(Category, "Send 2 recruits now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SendRecruits()
        {
            if (Replacements.SendRecruits(2) == null)
                Messages.Message("could not send recruits (see log with verbose logging)", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Request promotion board (no cooldown)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RequestBoard()
        {
            CommandState.Current?.ResetBoardCooldown();
            AcceptanceReport can = Board.CanRequest();
            if (!can.Accepted)
            {
                Messages.Message(can.Reason ?? "cannot request a board", MessageTypeDefOf.RejectInput, false);
                return;
            }
            Board.Request(Find.CurrentMap);
        }

        [DebugAction(Category, "Standing -25", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void StandingDown() => Standing.Penalize(25, null);

        [DebugAction(Category, "Standing to 100", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void StandingFull() => Standing.Set(100);

        [DebugAction(Category, "Skip overstretch grace", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SkipGrace()
        {
            CommandState command = CommandState.Current;
            command?.BackdateOverstretch((int)(PMC_DefOf.PMC_Command.overstretchGraceDays * GenDate.TicksPerDay));
            command?.Update();
        }

        [DebugAction(Category, "Log PMC status", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogStatus(Pawn p)
        {
            Faction pmc = PMCFaction.Faction;
            RoyalTitleDef rank = Membership.RankOf(p);
            DischargeRecord record = PMCGameComponent.Instance?.PeekDischargeRecord(p);
            Log.Message($"[PMC] {p}: status={Membership.Status(p)} rank={rank?.defName ?? "none"} " +
                        $"performance={(pmc != null ? p.royalty?.GetFavor(pmc) : null)} " +
                        $"conceited={p.royalty?.GetCurrentTitleInFaction(pmc)?.conceited} " +
                        $"food={p.foodRestriction?.CurrentFoodPolicy?.label} apparel={p.outfits?.CurrentApparelPolicy?.label} " +
                        $"stored={(record != null ? record.rank.defName + "/" + record.performance : "none")}");
        }
    }
}
