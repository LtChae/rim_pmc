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
        private string lostDropReason;
        private int lastDropTick = -1;
        private int lastDropCount;
        private int quartermasterAwayUntil = -1;
        private bool quartermasterReturning;
        private FoodPolicy followerFoodPolicy;
        private ApparelPolicy followerApparelPolicy;
        private PlanManager plans = new PlanManager();
        private CommandState command = new CommandState();
        private Redeployment redeploy = new Redeployment();
        private ServiceContract contract = new ServiceContract();
        private CampaignManager campaign = new CampaignManager();
        private HashSet<int> sweptWaypoints = new HashSet<int>();
        private bool empireRelationsRepaired;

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

        public ServiceContract Contract => contract;

        public CampaignManager Campaign => campaign;

        /// <summary>IDs of Patrol waypoint sites already swept (PatrolWaypoints).</summary>
        public HashSet<int> SweptWaypoints => sweptWaypoints;

        public override void StartedNewGame()
        {
            contract.Notify_StartedNewGame();
            empireRelationsRepaired = true;
            EnsureFactions(resetStanding: true);
            if (PMCSelfTest.RequestedByEnvironment)
                LongEventHandler.ExecuteWhenFinished(() => PMCSelfTest.Run(saveAndReload: true));
        }

        public override void LoadedGame()
        {
            bool migratedUnsigned = contract.Notify_LoadedGame();
            EnsureFactions(resetStanding: false, unpin: migratedUnsigned);
            if (!empireRelationsRepaired)
            {
                RivalRelations.RepairEmpireRelations();
                empireRelationsRepaired = true;
            }
            if (PMCSelfTest.AwaitingLoadCheck)
                LongEventHandler.ExecuteWhenFinished(PMCSelfTest.RunAfterLoad);
            if (PMCSelfTest.AwaitingMigrationCheck)
                LongEventHandler.ExecuteWhenFinished(PMCSelfTest.RunMigrationCheck);
        }

        public override void GameComponentOnGUI() => PMCSelfTest.OnGUI();

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % PlanManager.UpkeepInterval == 0)
                plans.Upkeep();
            if (now % SweepInterval != 0)
                return;
            Sweep();
            Quartermaster.EnsureAll();
            PatrolWaypoints.RepairStalled();
            if (!ServiceContract.Signed)
            {
                contract.Update(now);
                return;
            }
            if (nextSupplyTick <= 0)
                nextSupplyTick = now + SupplyIntervalTicks;
            else if (now >= nextSupplyTick)
                RunScheduledDrop();

            if (nextContractTick <= 0)
                nextContractTick = now + (int)(Contracts.Pool.firstOfferDays * GenDate.TicksPerDay);
            else if (now >= nextContractTick)
            {
                nextContractTick = now + (int)(Contracts.Pool.intervalDays.RandomInRange * GenDate.TicksPerDay);
                if (PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(Membership.IsMember))
                    Contracts.TryOffer();
            }
            redeploy.Update(now);
            campaign.Update(now);
        }

        /// <summary>A Logistics plan shortens the interval for drops scheduled while it stands; low standing lengthens it.</summary>
        private static int SupplyIntervalTicks => (int)(Entitlement.Def.intervalDays * GenDate.TicksPerDay * PlanManager.SupplyIntervalFactor() / SupplyDrops.StandingFactor);

        public static int CurrentSupplyIntervalTicks => SupplyIntervalTicks;

        /// <summary>Ticks until the next scheduled supply drop.</summary>
        public int TicksUntilSupply => nextSupplyTick - Find.TickManager.TicksGame;

        // ---------------- fortunes of war ----------------

        /// <summary>Whether the next scheduled drop will be lost (see IncidentWorker_PMCSupplyDropLost).</summary>
        public bool NextDropLost => lostDropReason != null;

        public void MarkNextDropLost(string reasonKey) => lostDropReason = reasonKey;

        /// <summary>When the last scheduled drop came down (-1 if none yet), and how many items it brought.</summary>
        public int LastDropTick => lastDropTick;

        public int LastDropCount => lastDropCount;

        /// <summary>
        /// The drop that is due: delivered, or skipped with a reminder if it was lost. Either way the next one is
        /// scheduled, and since drops top up to entitlement, it makes up the shortfall. Returns the items dropped.
        /// </summary>
        public int RunScheduledDrop(bool instant = false)
        {
            nextSupplyTick = Find.TickManager.TicksGame + SupplyIntervalTicks;
            if (lostDropReason == null)
            {
                int count = SupplyDrops.DeliverAll(instant: instant);
                if (count > 0)
                {
                    lastDropTick = Find.TickManager.TicksGame;
                    lastDropCount = count;
                }
                return count;
            }
            Messages.Message("PMC_SupplyDropLostDue".Translate(lostDropReason.Translate()), MessageTypeDefOf.NegativeEvent);
            lostDropReason = null;
            return 0;
        }

        /// <summary>While set and in the future, the Quartermaster is called away and stays out of orbit.</summary>
        public bool QuartermasterAway => quartermasterAwayUntil > Find.TickManager.TicksGame;

        public int QuartermasterAwayUntil => quartermasterAwayUntil;

        public void SendQuartermasterAway(int ticks)
        {
            quartermasterAwayUntil = Find.TickManager.TicksGame + ticks;
            quartermasterReturning = true;
        }

        /// <summary>True once, when the Quartermaster comes back after being called away.</summary>
        public bool TakeQuartermasterReturn()
        {
            bool returning = quartermasterReturning;
            quartermasterReturning = false;
            return returning;
        }

        /// <summary>Self-test: ends the absence now.</summary>
        public void EndQuartermasterAbsenceForTest() => quartermasterAwayUntil = -1;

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
            bool signed = ServiceContract.Signed;
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction;
            List<Pawn> newlyEligible = null;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (!pawn.RaceProps.Humanlike)
                    continue;
                StatusRules.Enforce(pawn);
                // Before signing there is no unit, so nobody is a follower of it.
                if (!signed)
                    continue;
                RefreshPolicies(pawn);

                bool eligible = Membership.IsMember(pawn) && MembershipActions.CanBePromoted(pawn);
                if (!eligible)
                    announcedEligible.Remove(pawn);
                else if (announcedEligible.Add(pawn))
                    (newlyEligible ??= new List<Pawn>()).Add(pawn);
            }
            if (newlyEligible != null)
                SendPromotionLetter(newlyEligible);
            if (signed)
            {
                command.Update();
                RivalRelations.EnforceLocked();
            }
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
        /// Creates a company in saves that predate the mod, gives every company its color and keeps them hostile to
        /// each other. The employer is pinned as an ally: standing (goodwill) starts at 100 in a new game or when the
        /// company is first added, and on load it keeps whatever the unit has earned. Every other company, and every
        /// company before signing, is an ordinary faction that pays no Performance.
        /// </summary>
        private void EnsureFactions(bool resetStanding, bool unpin = false)
        {
            if (PMCFaction.All.Count == 0)
            {
                resetStanding = true;
                FactionGenerator.CreateFactionAndAddToManager(PMC_DefOf.PMC_Company);
                if (PMCFaction.All.Count == 0)
                {
                    Log.Error("[PMC] could not create the company faction");
                    return;
                }
                Log.Message("[PMC] added the company faction to this save");
            }
            contract.EnsureEmployer();
            CompanyColors.AssignMissing();
            RivalRelations.EnforceBetweenCompanies();

            Faction employer = contract.Employer;
            Faction player = Faction.OfPlayer;
            foreach (Faction pmc in PMCFaction.All.ToList())
            {
                if (pmc == employer)
                {
                    PinAlliance(pmc, resetStanding);
                    continue;
                }
                pmc.allowRoyalFavorRewards = false;
                // Saves from before service contracts pinned the company to every colony; unpin it once.
                FactionRelation relation = pmc.RelationWith(player, allowNull: true);
                if (unpin && relation != null && relation.kind == FactionRelationKind.Ally)
                {
                    relation.baseGoodwill = 0;
                    relation.kind = FactionRelationKind.Neutral;
                    FactionRelation back = player.RelationWith(pmc, allowNull: true);
                    if (back != null)
                    {
                        back.baseGoodwill = 0;
                        back.kind = FactionRelationKind.Neutral;
                    }
                }
            }
            RivalRelations.EnforceLocked();
        }

        /// <summary>The company under contract: an ally that pays Performance, standing reset to 100 if asked.</summary>
        public static void PinAlliance(Faction pmc, bool resetStanding)
        {
            pmc.allowRoyalFavorRewards = true;
            Faction player = Faction.OfPlayer;
            SetAllied(pmc.RelationWith(player, allowNull: true), resetStanding);
            SetAllied(player.RelationWith(pmc, allowNull: true), resetStanding);
            // Natural goodwill is cached; without this, hits keep being scaled against the pre-contract level.
            Find.GoodwillSituationManager?.RecalculateAll(canSendHostilityChangedLetter: false);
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
        public static bool WillBeSaved(Pawn pawn) =>
            pawn != null && !pawn.Discarded && (pawn.Spawned || pawn.ParentHolder != null || pawn.IsWorldPawn());

        /// <summary>
        /// For our own Scribe_References: a plain reference to a destroyed thing is written as "null" (vanilla's
        /// CheckSaveReferenceToDestroyedThing), so a destroyed pawn must be dropped before saving too.
        /// </summary>
        public static bool WillBeSavedAsReference(Pawn pawn) => WillBeSaved(pawn) && !pawn.Destroyed;

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                dischargeRecords.RemoveAll(kv => !WillBeSavedAsReference(kv.Key));
                appliedPolicyStatus.RemoveAll(kv => !WillBeSavedAsReference(kv.Key));
                announcedEligible.RemoveWhere(p => !WillBeSavedAsReference(p));
            }
            // logNullErrors off: saves written before WillBeSavedAsReference can hold null keys; PostLoadInit drops them.
            Scribe_Collections.Look(ref dischargeRecords, "dischargeRecords", LookMode.Reference, LookMode.Deep, ref tmpRecordPawns, ref tmpRecords, logNullErrors: false);
            Scribe_Collections.Look(ref appliedPolicyStatus, "appliedPolicyStatus", LookMode.Reference, LookMode.Value, ref tmpStatusPawns, ref tmpStatuses, logNullErrors: false);
            Scribe_Collections.Look(ref announcedEligible, "announcedEligible", LookMode.Reference);
            Scribe_Values.Look(ref nextSupplyTick, "nextSupplyTick");
            Scribe_Values.Look(ref nextContractTick, "nextContractTick");
            Scribe_Values.Look(ref empireRelationsRepaired, "empireRelationsRepaired");
            Scribe_Values.Look(ref lostDropReason, "lostDropReason");
            Scribe_Values.Look(ref lastDropTick, "lastDropTick", -1);
            Scribe_Values.Look(ref lastDropCount, "lastDropCount");
            Scribe_Values.Look(ref quartermasterAwayUntil, "quartermasterAwayUntil", -1);
            Scribe_Values.Look(ref quartermasterReturning, "quartermasterReturning");
            Scribe_References.Look(ref followerFoodPolicy, "followerFoodPolicy");
            Scribe_References.Look(ref followerApparelPolicy, "followerApparelPolicy");
            Scribe_Deep.Look(ref plans, "plans");
            Scribe_Deep.Look(ref command, "command");
            Scribe_Deep.Look(ref redeploy, "redeploy");
            Scribe_Deep.Look(ref contract, "contract");
            Scribe_Deep.Look(ref campaign, "campaign");
            Scribe_Collections.Look(ref sweptWaypoints, "sweptWaypoints", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (contract == null)
                    contract = new ServiceContract();
                if (plans == null)
                    plans = new PlanManager();
                if (command == null)
                    command = new CommandState();
                if (redeploy == null)
                    redeploy = new Redeployment();
                if (campaign == null)
                    campaign = new CampaignManager();
                if (sweptWaypoints == null)
                    sweptWaypoints = new HashSet<int>();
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
