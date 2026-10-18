using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>Game-wide PMC state and periodic upkeep.</summary>
    public class PMCGameComponent : GameComponent
    {
        public const int SweepInterval = 2500;

        private Dictionary<Pawn, DischargeRecord> dischargeRecords = new Dictionary<Pawn, DischargeRecord>();
        private Dictionary<Pawn, MemberStatus> appliedPolicyStatus = new Dictionary<Pawn, MemberStatus>();
        private HashSet<Pawn> announcedEligible = new HashSet<Pawn>();
        private int nextSupplyTick;
        private int nextContractTick;
        private FoodPolicy followerFoodPolicy;
        private ApparelPolicy followerApparelPolicy;
        private PlanManager plans = new PlanManager();
        private CommandState command = new CommandState();
        private Redeployment redeploy = new Redeployment();

        // Scribe working lists
        private List<Pawn> tmpRecordPawns;
        private List<DischargeRecord> tmpRecords;
        private List<Pawn> tmpStatusPawns;
        private List<MemberStatus> tmpStatuses;

        public PMCGameComponent(Game game)
        {
        }

        public static PMCGameComponent Instance => Current.Game?.GetComponent<PMCGameComponent>();

        public PlanManager Plans => plans;

        public CommandState Command => command;

        public Redeployment Redeploy => redeploy;

        public override void StartedNewGame()
        {
            PMCFaction.ClearCache();
            EnsureFaction(resetStanding: true);
            if (PMCSelfTest.RequestedByEnvironment)
                LongEventHandler.ExecuteWhenFinished(() => PMCSelfTest.Run(saveAndReload: true));
        }

        public override void LoadedGame()
        {
            PMCFaction.ClearCache();
            EnsureFaction(resetStanding: false);
            if (PMCSelfTest.AwaitingLoadCheck)
                LongEventHandler.ExecuteWhenFinished(PMCSelfTest.RunAfterLoad);
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % PlanManager.UpkeepInterval == 0)
                plans.Upkeep();
            if (now % SweepInterval != 0)
                return;
            Sweep();
            if (nextSupplyTick <= 0)
                nextSupplyTick = now + SupplyIntervalTicks;
            else if (now >= nextSupplyTick)
            {
                nextSupplyTick = now + SupplyIntervalTicks;
                SupplyDrops.DeliverAll();
            }

            if (nextContractTick <= 0)
                nextContractTick = now + (int)(Contracts.Pool.firstOfferDays * GenDate.TicksPerDay);
            else if (now >= nextContractTick)
            {
                nextContractTick = now + (int)(Contracts.Pool.intervalDays.RandomInRange * GenDate.TicksPerDay);
                if (PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(Membership.IsMember))
                    Contracts.TryOffer();
            }
            redeploy.Update(now);
        }

        /// <summary>A Logistics plan shortens the interval for drops scheduled while it stands; low standing lengthens it.</summary>
        private static int SupplyIntervalTicks => (int)(Entitlement.Def.intervalDays * GenDate.TicksPerDay * PlanManager.SupplyIntervalFactor() / Standing.SupplyFactor);

        public static int CurrentSupplyIntervalTicks => SupplyIntervalTicks;

        /// <summary>Ticks until the next scheduled supply drop.</summary>
        public int TicksUntilSupply => nextSupplyTick - Find.TickManager.TicksGame;

        // ---------------- discharge records ----------------

        public void StoreDischargeRecord(Pawn pawn, DischargeRecord record) => dischargeRecords[pawn] = record;

        public DischargeRecord TakeDischargeRecord(Pawn pawn)
        {
            if (pawn == null || !dischargeRecords.TryGetValue(pawn, out DischargeRecord record))
                return null;
            dischargeRecords.Remove(pawn);
            return record;
        }

        public DischargeRecord PeekDischargeRecord(Pawn pawn)
        {
            return pawn != null && dischargeRecords.TryGetValue(pawn, out DischargeRecord record) ? record : null;
        }

        // ---------------- policies ----------------

        public FoodPolicy FollowerFoodPolicy()
        {
            if (followerFoodPolicy == null || !Current.Game.foodRestrictionDatabase.AllFoodRestrictions.Contains(followerFoodPolicy))
                followerFoodPolicy = PolicyManager.MakeFollowerFoodPolicy();
            return followerFoodPolicy;
        }

        public ApparelPolicy FollowerApparelPolicy()
        {
            if (followerApparelPolicy == null || !Current.Game.outfitDatabase.AllOutfits.Contains(followerApparelPolicy))
                followerApparelPolicy = PolicyManager.MakeFollowerApparelPolicy();
            return followerApparelPolicy;
        }

        /// <summary>Applies the status policies once per status change, so later player overrides stick.</summary>
        public void RefreshPolicies(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Faction == null || !pawn.Faction.IsPlayer)
                return;
            MemberStatus status = Membership.Status(pawn);
            if (appliedPolicyStatus.TryGetValue(pawn, out MemberStatus applied) && applied == status)
                return;
            PolicyManager.Apply(pawn);
            appliedPolicyStatus[pawn] = status;
        }

        // ---------------- upkeep ----------------

        /// <summary>Safety net behind the status-change patches: catches anything they missed.</summary>
        private void Sweep()
        {
            if (PMCFaction.Faction == null)
                return;
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction;
            List<Pawn> newlyEligible = null;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (!pawn.RaceProps.Humanlike)
                    continue;
                StatusRules.Enforce(pawn);
                RefreshPolicies(pawn);

                bool eligible = Membership.IsMember(pawn) && MembershipActions.CanBePromoted(pawn);
                if (!eligible)
                    announcedEligible.Remove(pawn);
                else if (announcedEligible.Add(pawn))
                    (newlyEligible ??= new List<Pawn>()).Add(pawn);
            }
            if (newlyEligible != null)
                SendPromotionLetter(newlyEligible);
            command.Update();
        }

        // ---------------- promotions ----------------

        public void ForgetPromotionNotices(IEnumerable<Pawn> pawns)
        {
            foreach (Pawn pawn in pawns)
                announcedEligible.Remove(pawn);
        }

        private static void SendPromotionLetter(List<Pawn> pawns)
        {
            var names = new List<string>();
            foreach (Pawn pawn in pawns)
            {
                string line = "  - " + pawn.LabelShortCap + ": " + MembershipActions.NextPromotion(pawn).GetLabelCapFor(pawn);
                if (Membership.IsOfficer(pawn) && !MembershipActions.AnyLocalPresiderFor(pawn))
                    line += " (" + "PMC_PromotionEligibleBoard".Translate() + ")";
                names.Add(line);
            }
            Find.LetterStack.ReceiveLetter("PMC_PromotionEligibleLabel".Translate(),
                "PMC_PromotionEligibleText".Translate(string.Join("\n", names).Named("LIST")),
                LetterDefOf.PositiveEvent, new LookTargets(pawns));
        }

        /// <summary>
        /// Creates the company in saves that predate the mod, and pins it as an ally. Standing (goodwill) starts at
        /// 100 in a new game or when the company is first added; on load it keeps whatever the unit has earned.
        /// </summary>
        private static void EnsureFaction(bool resetStanding)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc == null)
            {
                resetStanding = true;
                FactionGenerator.CreateFactionAndAddToManager(PMC_DefOf.PMC_Company);
                PMCFaction.ClearCache();
                pmc = PMCFaction.Faction;
                if (pmc == null)
                {
                    Log.Error("[PMC] could not create the company faction");
                    return;
                }
                Log.Message("[PMC] added the company faction to this save");
            }

            pmc.allowRoyalFavorRewards = true;
            Faction player = Faction.OfPlayer;
            SetAllied(pmc.RelationWith(player, allowNull: true), resetStanding);
            SetAllied(player.RelationWith(pmc, allowNull: true), resetStanding);
        }

        private static void SetAllied(FactionRelation relation, bool resetStanding)
        {
            if (relation == null)
                return;
            int floor = PMC_DefOf.PMC_Command.standingFloor;
            if (resetStanding)
                relation.baseGoodwill = 100;
            else if (relation.baseGoodwill < floor)
                relation.baseGoodwill = floor;
            relation.kind = FactionRelationKind.Ally;
        }

        /// <summary>
        /// A pawn that won't be saved (discarded, or never placed anywhere) would leave a dangling reference that
        /// fails to resolve on load.
        /// </summary>
        private static bool WillBeSaved(Pawn pawn) =>
            pawn != null && !pawn.Discarded && (pawn.Spawned || pawn.ParentHolder != null || pawn.IsWorldPawn());

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                dischargeRecords.RemoveAll(kv => !WillBeSaved(kv.Key));
                appliedPolicyStatus.RemoveAll(kv => !WillBeSaved(kv.Key));
                announcedEligible.RemoveWhere(p => !WillBeSaved(p));
            }
            Scribe_Collections.Look(ref dischargeRecords, "dischargeRecords", LookMode.Reference, LookMode.Deep, ref tmpRecordPawns, ref tmpRecords);
            Scribe_Collections.Look(ref appliedPolicyStatus, "appliedPolicyStatus", LookMode.Reference, LookMode.Value, ref tmpStatusPawns, ref tmpStatuses);
            Scribe_Collections.Look(ref announcedEligible, "announcedEligible", LookMode.Reference);
            Scribe_Values.Look(ref nextSupplyTick, "nextSupplyTick");
            Scribe_Values.Look(ref nextContractTick, "nextContractTick");
            Scribe_References.Look(ref followerFoodPolicy, "followerFoodPolicy");
            Scribe_References.Look(ref followerApparelPolicy, "followerApparelPolicy");
            Scribe_Deep.Look(ref plans, "plans");
            Scribe_Deep.Look(ref command, "command");
            Scribe_Deep.Look(ref redeploy, "redeploy");

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (plans == null)
                    plans = new PlanManager();
                if (command == null)
                    command = new CommandState();
                if (redeploy == null)
                    redeploy = new Redeployment();
                if (dischargeRecords == null)
                    dischargeRecords = new Dictionary<Pawn, DischargeRecord>();
                if (appliedPolicyStatus == null)
                    appliedPolicyStatus = new Dictionary<Pawn, MemberStatus>();
                if (announcedEligible == null)
                    announcedEligible = new HashSet<Pawn>();
                announcedEligible.RemoveWhere(p => p == null);
                dischargeRecords.RemoveAll(kv => kv.Key == null || kv.Value?.rank == null);
                appliedPolicyStatus.RemoveAll(kv => kv.Key == null);
            }
        }
    }
}
