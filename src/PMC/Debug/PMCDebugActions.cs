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

        [DebugAction(Category, "Complete plan orders (first officer backs them)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CompletePlanOrders()
        {
            Pawn officer = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Find(Membership.IsOfficer);
            if (officer == null)
            {
                Messages.Message("no officer to back the plan", MessageTypeDefOf.RejectInput, false);
                return;
            }
            foreach (Building_OperationsTable table in Building_OperationsTable.AllTables())
            {
                if (table.orderedPlan != null)
                    table.DoDraftWork(officer, table.orderedPlan.workAmount);
            }
        }

        [DebugAction(Category, "Make plan reviews overdue (1 day)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void MakeReviewsOverdue()
        {
            PlanManager manager = PlanManager.Current;
            if (manager == null)
                return;
            foreach (Plan plan in manager.ActivePlans)
                plan.lastReviewTick = Find.TickManager.TicksGame - plan.def.ReviewIntervalTicks - GenDate.TicksPerDay;
        }

        [DebugAction(Category, "Log plans", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogPlans()
        {
            PlanManager manager = PlanManager.Current;
            if (manager == null || manager.ActivePlans.Count == 0)
            {
                Log.Message("[PMC] no active plans");
                return;
            }
            foreach (Plan plan in manager.ActivePlans)
                Log.Message($"[PMC] plan {plan.def.defName}: backer {plan.backer?.LabelShort}, quality {plan.quality:0.00}, strength {plan.Strength:0.00}, overdue {plan.DaysOverdue:0.0}d");
        }

        [DebugAction(Category, "Run self-test (changes this colony!)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SelfTest() => PMCSelfTest.Run(saveAndReload: false);

        [DebugAction(Category, "Offer contract now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OfferContract()
        {
            if (Contracts.TryOffer() == null)
                Messages.Message("no contract could be generated right now (see log with verbose logging)", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Supply drop now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SupplyDropNow()
        {
            int count = SupplyDrops.DeliverAll();
            if (count == 0)
                Messages.Message("no shortfall, no beacon, or no members", MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Log capacity", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogCapacity()
        {
            Log.Message($"[PMC] capacity {Capacity.Used()}/{Capacity.Total()}, next supply in {PMCGameComponent.Instance?.TicksUntilSupply.ToStringTicksToPeriod()}");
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
