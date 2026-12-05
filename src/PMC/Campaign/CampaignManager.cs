using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    public enum CampaignPhase
    {
        /// <summary>No campaign has opened yet; the first opens some days after signing.</summary>
        NotStarted,
        Active,
        /// <summary>A campaign was won and HQ has offered Rotating Out; the redeployment waits on the answer.</summary>
        AwaitingRotation,
        /// <summary>A campaign was won and the unit is moving to a new sector.</summary>
        AwaitingRedeploy,
        /// <summary>A short breather before the next campaign opens.</summary>
        StandingDown
    }

    /// <summary>One won campaign, for the history list.</summary>
    public class CampaignRecord : IExposable
    {
        public string operation;
        public string targetName;
        public int wonTick;
        public int assaultMembers;

        public void ExposeData()
        {
            Scribe_Values.Look(ref operation, "operation");
            Scribe_Values.Look(ref targetName, "targetName");
            Scribe_Values.Look(ref wonTick, "wonTick");
            Scribe_Values.Look(ref assaultMembers, "assaultMembers");
        }
    }

    /// <summary>
    /// HQ's campaigns: one offensive at a time against one enemy faction. Analyzed Intel goes into a pool; when the
    /// pool covers the next stage's cost, the cost is spent and HQ offers that stage's mission. Winning the last
    /// stage (the assault on the enemy FOB) wins the campaign; the unit then redeploys and, after a stand-down, the
    /// next campaign opens. Three won campaigns earn Rotating Out. Mission outcomes are read from the quest's state,
    /// as Redeployment does. Owned and saved by PMCGameComponent.
    /// </summary>
    public class CampaignManager : IExposable
    {
        public const int NotScheduled = -1;

        private CampaignPhase phase = CampaignPhase.NotStarted;
        private int nextOpenTick = NotScheduled;
        private int nextTargetCheckTick = NotScheduled;
        private Faction target;
        private Faction lastTarget;
        private string operationName;
        private List<QuestScriptDef> stages = new List<QuestScriptDef>();
        private List<int> stageCosts = new List<int>();
        private List<int> stageWonTicks = new List<int>();
        private int stage;
        private int pool;
        private bool stageUnlocked;
        private Quest mission;
        private int reofferTick = NotScheduled;
        private WorldObject enemyFOB;
        private PlanetTile fobTile = PlanetTile.Invalid;
        private float garrisonFactor = 1f;
        private int wins;
        private List<CampaignRecord> history = new List<CampaignRecord>();
        private Quest redeployOrder;
        private Quest rotation;
        private int nextRotationTick = NotScheduled;
        private HashSet<int> rolledPawns = new HashSet<int>();

        public static CampaignManager Current => PMCGameComponent.Instance?.Campaign;

        public static CampaignDef Def => PMC_DefOf.PMC_Campaign;

        public CampaignPhase Phase => phase;

        /// <summary>The faction the current campaign fights; null between campaigns or while HQ looks for one.</summary>
        public Faction Target => phase == CampaignPhase.Active ? target : null;

        /// <summary>The current target, or between campaigns the last one (its fighters still carry Intel).</summary>
        public Faction RecentTarget => target ?? lastTarget;

        public string OperationName => operationName;

        public IReadOnlyList<QuestScriptDef> Stages => stages;

        public IReadOnlyList<int> StageWonTicks => stageWonTicks;

        /// <summary>Index of the stage being worked on (0-based). Equals the number of stages won.</summary>
        public int Stage => stage;

        public int Pool => pool;

        public bool StageUnlocked => stageUnlocked;

        public Quest Mission => mission;

        public int ReofferTick => reofferTick;

        public int NextOpenTick => nextOpenTick;

        public WorldObject EnemyFOB => enemyFOB;

        public PlanetTile FOBTile => fobTile;

        public float GarrisonFactor => garrisonFactor;

        public int Wins => wins;

        public IReadOnlyList<CampaignRecord> History => history;

        public Quest RotationOffer => rotation;

        public int NextRotationTick => nextRotationTick;

        public Quest RedeployOrder => redeployOrder;

        /// <summary>Intel drops from the first campaign's opening on.</summary>
        public bool DropsActive => phase != CampaignPhase.NotStarted || wins > 0;

        public bool InCampaign => phase == CampaignPhase.Active;

        public bool OnLastStage => InCampaign && stage == stages.Count - 1;

        public int CurrentCost => InCampaign ? CostOf(stage) : 0;

        /// <summary>Intel cost of a stage of the current track.</summary>
        public int CostOf(int index) => index >= 0 && index < stageCosts.Count ? stageCosts[index] : 0;

        // ---------------- schedule ----------------

        public void Update(int now)
        {
            switch (phase)
            {
                case CampaignPhase.NotStarted:
                    if (nextOpenTick == NotScheduled)
                        nextOpenTick = now + (int)(Def.firstCampaignDays.RandomInRange * GenDate.TicksPerDay);
                    else if (now >= nextOpenTick)
                        TryOpen(now);
                    break;
                case CampaignPhase.StandingDown:
                    if (now >= nextOpenTick)
                        TryOpen(now);
                    break;
                case CampaignPhase.AwaitingRedeploy:
                    if (redeployOrder == null || redeployOrder.State != QuestState.NotYetAccepted && redeployOrder.State != QuestState.Ongoing)
                        BeginStandDown(now);
                    break;
                case CampaignPhase.AwaitingRotation:
                    break;
                case CampaignPhase.Active:
                    if (now >= nextTargetCheckTick)
                    {
                        nextTargetCheckTick = now + (int)(Def.targetCheckDays * GenDate.TicksPerDay);
                        CheckTarget();
                    }
                    UpdateMission(now);
                    TryUnlock();
                    break;
            }
            UpdateRotation(now);
        }

        /// <summary>Opens a campaign if HQ can find a target; otherwise looks again tomorrow.</summary>
        private void TryOpen(int now)
        {
            if (!Open())
                nextOpenTick = now + (int)(Def.targetCheckDays * GenDate.TicksPerDay);
        }

        /// <summary>Opens the next campaign now: target, operation name and track. False if no faction qualifies.</summary>
        public bool Open()
        {
            Faction chosen = ChooseTarget(lastTarget);
            if (chosen == null)
            {
                PMCMod.Debug("campaign: no target qualifies");
                return false;
            }
            target = chosen;
            phase = CampaignPhase.Active;
            nextOpenTick = NotScheduled;
            nextTargetCheckTick = Find.TickManager.TicksGame + (int)(Def.targetCheckDays * GenDate.TicksPerDay);
            operationName = NameOperation();
            List<QuestScriptDef> middle = PickMiddleMissions(stages.Count > 2 ? stages.Skip(1).Take(stages.Count - 2) : null);
            stages.Clear();
            stageWonTicks.Clear();
            stages.Add(Def.firstMission);
            stages.AddRange(middle);
            stages.Add(Def.lastMission);
            stageCosts = Def.CostsFor(stages.Count);
            stage = 0;
            stageUnlocked = false;
            mission = null;
            reofferTick = NotScheduled;
            RemoveEnemyFOB();
            fobTile = PlanetTile.Invalid;
            garrisonFactor = 1f;
            redeployOrder = null;

            var track = new List<string>();
            for (int i = 0; i < stages.Count; i++)
                track.Add("  " + (i + 1) + ". " + StageLabel(i) + " (" + "PMC_CampaignIntelCost".Translate(CostOf(i)) + ")");
            Find.LetterStack.ReceiveLetter("PMC_CampaignOpenedLabel".Translate(operationName.Named("OPERATION")),
                "PMC_CampaignOpenedText".Translate(operationName.Named("OPERATION"), target.Named("TARGET"), string.Join("\n", track).Named("TRACK")),
                LetterDefOf.NeutralEvent, LookTargets.Invalid, PMCFaction.Faction);
            PMCMod.Debug($"campaign opened: {operationName} vs {target.Name}, stages {string.Join(", ", stages.Select(s => s.defName))}");
            TryUnlock();
            return true;
        }

        /// <summary>
        /// The middle stages of a new campaign: a random number of distinct missions in random order, never the same
        /// set as the previous campaign's when another set is possible.
        /// </summary>
        public static List<QuestScriptDef> PickMiddleMissions(IEnumerable<QuestScriptDef> previous)
        {
            var last = previous != null ? new HashSet<QuestScriptDef>(previous) : null;
            List<QuestScriptDef> picked = null;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                picked = Def.middleMissions.InRandomOrder().Take(Def.middleStageCount.RandomInRange).ToList();
                if (last == null || !last.SetEquals(picked))
                    break;
            }
            return picked;
        }

        private string NameOperation()
        {
            var used = new HashSet<string>(history.Select(h => h.operation));
            if (operationName != null)
                used.Add(operationName);
            return NameGenerator.GenerateName(Def.operationNamer, n => !used.Contains(n));
        }

        public string StageLabel(int index) =>
            index >= 0 && index < stages.Count && stages[index] != null ? stages[index].LabelCap.Resolve() : "?";

        // ---------------- target ----------------

        /// <summary>
        /// A faction a campaign may fight: hostile to the colony and the employer, not hidden, humanlike, able to
        /// field a combat group, and holding at least one settlement.
        /// </summary>
        public static bool IsValidTarget(Faction faction)
        {
            if (!ContractTarget.CanForce(faction) || faction.Hidden || faction.temporary || !faction.def.humanlikeFaction)
                return false;
            Faction employer = PMCFaction.Faction;
            if (employer != null && !faction.HostileTo(employer))
                return false;
            if (!CampaignMissions.CanHoldOutpost(faction))
                return false;
            return Find.WorldObjects.Settlements.Any(s => s.Faction == faction);
        }

        /// <summary>
        /// A rival company if there is one, otherwise any valid hostile faction; weighted toward the one whose
        /// nearest settlement is closest to the unit. Avoids <paramref name="avoid"/> when there is another choice.
        /// </summary>
        public static Faction ChooseTarget(Faction avoid)
        {
            List<Faction> candidates = PMCFaction.All.Where(f => ContractTarget.IsTargetable(f) && IsValidTarget(f)).ToList();
            if (candidates.Count == 0)
                candidates = Find.FactionManager.AllFactionsListForReading.Where(IsValidTarget).ToList();
            if (candidates.Count > 1)
                candidates.Remove(avoid);
            if (candidates.Count == 0)
                return null;
            PlanetTile home = Redeployment.HomeMap()?.Tile ?? PlanetTile.Invalid;
            return candidates.RandomElementByWeight(f => 1f / (5f + NearestSettlementDistance(f, home)));
        }

        /// <summary>Tiles from <paramref name="from"/> to the faction's nearest settlement on the same layer.</summary>
        public static float NearestSettlementDistance(Faction faction, PlanetTile from)
        {
            if (!from.Valid)
                return 0f;
            float best = 1000f;
            foreach (Settlement s in Find.WorldObjects.Settlements)
            {
                if (s.Faction == faction && s.Tile.Layer == from.Layer)
                    best = System.Math.Min(best, Find.WorldGrid.ApproxDistanceInTiles(from, s.Tile));
            }
            return best;
        }

        /// <summary>The faction's settlement nearest to <paramref name="from"/>, or null.</summary>
        public static Settlement NearestSettlement(Faction faction, PlanetTile from) =>
            !from.Valid ? null : Find.WorldObjects.Settlements.Where(s => s.Faction == faction && s.Tile.Layer == from.Layer)
                .OrderBy(s => Find.WorldGrid.ApproxDistanceInTiles(from, s.Tile)).FirstOrDefault();

        /// <summary>
        /// If the target has been defeated or made peace, HQ moves the campaign to a new one. The stage is kept; an
        /// open mission ends with no penalty and its Intel comes back.
        /// </summary>
        private void CheckTarget()
        {
            if (target != null && IsValidTarget(target))
                return;
            Retarget();
        }

        /// <summary>Moves the campaign to a new target now (also a debug action). False if none qualifies.</summary>
        public bool Retarget()
        {
            Faction old = target;
            Faction next = ChooseTarget(old);
            if (next == old)
                next = null;
            // Nobody else to fight, and the current target still qualifies: nothing changes.
            if (next == null && old != null && IsValidTarget(old))
                return false;
            CancelMission(refund: true);
            // The enemy FOB belonged to the old target. Once Reconnaissance has been won, HQ finds the new one's.
            bool fobKnown = fobTile.Valid;
            RemoveEnemyFOB();
            target = next;
            if (old != null)
                lastTarget = old;
            if (next == null)
            {
                if (old != null)
                {
                    Find.LetterStack.ReceiveLetter("PMC_CampaignTargetLostLabel".Translate(),
                        "PMC_CampaignTargetLostText".Translate(operationName.Named("OPERATION"), old.Named("OLD")), LetterDefOf.NeutralEvent);
                }
                return false;
            }
            if (fobKnown)
            {
                PlanetTile tile = FindFOBTile(next);
                if (tile.Valid)
                    PlaceEnemyFOB(tile);
            }
            Find.LetterStack.ReceiveLetter("PMC_CampaignRetargetedLabel".Translate(),
                (old != null
                    ? "PMC_CampaignRetargetedText".Translate(operationName.Named("OPERATION"), old.Named("OLD"), next.Named("TARGET"))
                    : "PMC_CampaignTargetFoundText".Translate(operationName.Named("OPERATION"), next.Named("TARGET"))),
                LetterDefOf.NeutralEvent, LookTargets.Invalid, PMCFaction.Faction);
            PMCMod.Debug($"campaign retargeted: {old?.Name ?? "none"} -> {next.Name}");
            TryUnlock();
            return true;
        }

        // ---------------- intel and stages ----------------

        /// <summary>Analyzed Intel enters the pool. Unlocks the next stage if it now can.</summary>
        public void AddIntel(int amount)
        {
            if (amount <= 0)
                return;
            pool += amount;
            TryUnlock();
        }

        /// <summary>Debug, tests: sets the pool directly, without unlocking.</summary>
        public void SetPoolForTest(int value) => pool = value;

        /// <summary>When the pool covers the next stage, spends its cost and offers its mission.</summary>
        public void TryUnlock()
        {
            if (!InCampaign || target == null || stageUnlocked || mission != null || stage >= stages.Count)
                return;
            int cost = CostOf(stage);
            if (pool < cost)
                return;
            pool -= cost;
            stageUnlocked = true;
            PMCMod.Debug($"campaign stage {stage + 1} unlocked ({cost} intel, {pool} left)");
            OfferMission();
        }

        /// <summary>Offers the unlocked stage's mission now. Null (and a retry tomorrow) if it can't run.</summary>
        public Quest OfferMission()
        {
            int now = Find.TickManager.TicksGame;
            reofferTick = NotScheduled;
            QuestScriptDef script = stages[stage];
            Quest quest = script != null ? Contracts.Generate(script, rival: target) : null;
            if (quest == null)
            {
                reofferTick = now + GenDate.TicksPerDay;
                PMCMod.Debug($"campaign mission {script?.defName} could not run; retry tomorrow");
                return null;
            }
            mission = quest;
            CampaignRewards.Attach(quest, againstTarget: true);
            quest.AddPart(new QuestPart_PMCIgnoredPenalty());
            QuestUtility.SendLetterQuestAvailable(quest);
            PMCMod.Debug($"campaign mission offered: {script.defName}");
            return quest;
        }

        private void UpdateMission(int now)
        {
            if (mission == null)
            {
                if (stageUnlocked && reofferTick != NotScheduled && now >= reofferTick)
                    OfferMission();
                return;
            }
            switch (mission.State)
            {
                case QuestState.NotYetAccepted:
                case QuestState.Ongoing:
                    if (OnLastStage && mission.State == QuestState.Ongoing && enemyFOB != null)
                        RemoveEnemyFOB();
                    return;
                case QuestState.EndedSuccess:
                    WinStage();
                    return;
                case QuestState.EndedFailed:
                    FailStage();
                    return;
                default:
                    // Lapsed (or withdrawn): HQ offers it again later without spending more Intel.
                    mission = null;
                    reofferTick = now + (int)(Def.reofferDays * GenDate.TicksPerDay);
                    if (OnLastStage && enemyFOB == null && fobTile.Valid)
                        PlaceEnemyFOB(fobTile);
                    return;
            }
        }

        /// <summary>The open mission was won: the stage is complete. The last stage wins the campaign.</summary>
        public void WinStage()
        {
            Quest won = mission;
            mission = null;
            stageUnlocked = false;
            stageWonTicks.Add(Find.TickManager.TicksGame);
            stage++;
            PMCMod.Debug($"campaign stage {stage} won");
            if (stage >= stages.Count)
                WinCampaign(won);
            else
                TryUnlock();
        }

        /// <summary>The open mission failed after acceptance: the stage locks again with part of its Intel back.</summary>
        public void FailStage()
        {
            mission = null;
            stageUnlocked = false;
            int refund = (int)(CostOf(stage) * Def.failRefund);
            pool += refund;
            if (OnLastStage)
            {
                garrisonFactor *= Def.garrisonGrowth;
                if (fobTile.Valid && enemyFOB == null)
                    PlaceEnemyFOB(fobTile);
            }
            PMCMod.Debug($"campaign stage {stage + 1} failed; {refund} intel refunded");
            Messages.Message("PMC_CampaignStageFailed".Translate(StageLabel(stage).Named("STAGE"), refund.Named("REFUND")), MessageTypeDefOf.NegativeEvent);
        }

        /// <summary>HQ withdraws the open mission (retargeting, debug). No penalty; with <paramref name="refund"/> its Intel comes back.</summary>
        private void CancelMission(bool refund)
        {
            EndMissionQuietly();
            mission = null;
            reofferTick = NotScheduled;
            if (stageUnlocked && refund)
                pool += CostOf(stage);
            stageUnlocked = false;
            if (OnLastStage && enemyFOB == null && fobTile.Valid)
                PlaceEnemyFOB(fobTile);
        }

        /// <summary>Ends the open mission's quest with no outcome: no letter, no penalty, no pay.</summary>
        private void EndMissionQuietly()
        {
            if (mission != null && (mission.State == QuestState.NotYetAccepted || mission.State == QuestState.Ongoing))
                mission.End(QuestEndOutcome.Unknown, sendLetter: false);
        }

        // ---------------- winning ----------------

        private void WinCampaign(Quest assault)
        {
            Faction pmc = PMCFaction.Faction;
            int assaultMembers = assault?.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().FirstOrDefault()?.AllParticipants().Count ?? 0;
            var record = new CampaignRecord
            {
                operation = operationName,
                targetName = target?.Name ?? "?",
                wonTick = Find.TickManager.TicksGame,
                assaultMembers = assaultMembers
            };
            history.Add(record);
            wins++;

            // The whole unit won it: every member on the roster gets the bonus, wherever they are.
            var members = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Where(Membership.IsMember).ToList();
            if (pmc != null)
            {
                foreach (Pawn member in members)
                    member.royalty?.GainFavor(pmc, Def.campaignBonus);
            }
            Standing.Raise(Def.winStanding);

            lastTarget = target;
            target = null;
            stageUnlocked = false;
            mission = null;
            RemoveEnemyFOB();
            fobTile = PlanetTile.Invalid;

            string text = "PMC_CampaignWonText".Translate(record.operation.Named("OPERATION"), record.targetName.Named("TARGET"),
                Def.campaignBonus.Named("BONUS"), (pmc?.def.royalFavorLabel ?? "").Named("CURRENCY"), Def.winStanding.Named("STANDING"),
                wins.Named("WINS"), Def.campaignsToRotate.Named("NEEDED"));
            Find.LetterStack.ReceiveLetter("PMC_CampaignWonLabel".Translate(record.operation.Named("OPERATION")), text,
                LetterDefOf.PositiveEvent, new LookTargets(members), pmc);
            PMCMod.Debug($"campaign won: {record.operation} ({wins} won)");

            if (wins >= Def.campaignsToRotate && rotation == null && OfferRotation() != null)
            {
                phase = CampaignPhase.AwaitingRotation;
                return;
            }
            IssueRedeployment();
        }

        /// <summary>After a win, HQ moves the unit to a new sector; the next campaign opens after the move.</summary>
        private void IssueRedeployment()
        {
            redeployOrder = Redeployment.Current?.IssueNow();
            if (redeployOrder != null)
                phase = CampaignPhase.AwaitingRedeploy;
            else
                BeginStandDown(Find.TickManager.TicksGame);
        }

        private void BeginStandDown(int now)
        {
            redeployOrder = null;
            phase = CampaignPhase.StandingDown;
            nextOpenTick = now + (int)(Def.standDownDays.RandomInRange * GenDate.TicksPerDay);
        }

        // ---------------- enemy FOB ----------------

        /// <summary>
        /// A tile for the enemy FOB: 5-10 tiles from the unit's base, leaning toward the target's nearest settlement.
        /// </summary>
        public static PlanetTile FindFOBTile(Faction faction)
        {
            Map home = Redeployment.HomeMap();
            if (home == null)
                return PlanetTile.Invalid;
            Settlement toward = NearestSettlement(faction, home.Tile);
            PlanetTile best = PlanetTile.Invalid;
            float bestDist = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                if (!TileFinder.TryFindNewSiteTile(out PlanetTile tile, home.Tile, 5, 10, tileFinderMode: TileFinderMode.Random))
                    continue;
                float dist = toward != null ? Find.WorldGrid.ApproxDistanceInTiles(tile, toward.Tile) : Rand.Value;
                if (dist < bestDist)
                {
                    best = tile;
                    bestDist = dist;
                }
            }
            return best;
        }

        /// <summary>Marks the enemy FOB on the world map (Reconnaissance found it, or a failed assault left it standing).</summary>
        public void PlaceEnemyFOB(PlanetTile tile)
        {
            if (!tile.Valid || target == null)
                return;
            RemoveEnemyFOB();
            fobTile = tile;
            enemyFOB = WorldObjectMaker.MakeWorldObject(PMC_DefOf.PMC_EnemyFOB);
            enemyFOB.Tile = tile;
            enemyFOB.SetFaction(target);
            Find.WorldObjects.Add(enemyFOB);
        }

        private void RemoveEnemyFOB()
        {
            if (enemyFOB != null && !enemyFOB.Destroyed)
                enemyFOB.Destroy();
            enemyFOB = null;
        }

        // ---------------- Rotating Out ----------------

        private void UpdateRotation(int now)
        {
            if (rotation != null)
            {
                if (rotation.State == QuestState.NotYetAccepted || rotation.State == QuestState.Ongoing)
                    return;
                // Success rolls the credits; anything else means the unit stays for now.
                rotation = null;
                nextRotationTick = now + (int)(Def.rotationReofferDays * GenDate.TicksPerDay);
                if (phase == CampaignPhase.AwaitingRotation)
                    IssueRedeployment();
                return;
            }
            if (wins >= Def.campaignsToRotate && nextRotationTick != NotScheduled && now >= nextRotationTick)
            {
                if (OfferRotation() == null)
                    nextRotationTick = now + GenDate.TicksPerDay;
            }
        }

        /// <summary>HQ offers to lift the unit off the planet. Null if it can't run.</summary>
        public Quest OfferRotation()
        {
            if (Def.rotationQuest == null)
                return null;
            Quest quest = Contracts.Generate(Def.rotationQuest, sendLetter: true);
            if (quest != null)
            {
                rotation = quest;
                nextRotationTick = NotScheduled;
                PMCMod.Debug("Rotating Out offered");
            }
            return quest;
        }

        // ---------------- intel drops ----------------

        /// <summary>Records that this pawn has rolled for Intel. False if it already had.</summary>
        public bool MarkRolled(Pawn pawn) => rolledPawns.Add(pawn.thingIDNumber);

        public bool HasRolled(Pawn pawn) => rolledPawns.Contains(pawn.thingIDNumber);

        // ---------------- debug ----------------

        /// <summary>Debug, tests: wins the current stage as if its mission succeeded.</summary>
        public void DebugWinStage()
        {
            if (!InCampaign)
                return;
            EndMissionQuietly();
            WinStage();
        }

        /// <summary>Debug, tests: opens the next campaign now, whatever the phase.</summary>
        public bool DebugOpenNow()
        {
            if (InCampaign)
                CancelMission(refund: true);
            redeployOrder = null;
            return Open();
        }

        /// <summary>Debug, tests: sets the count of won campaigns (toward Rotating Out).</summary>
        public void DebugSetWins(int value) => wins = value;

        /// <summary>Tests: forgets every campaign, as in a fresh game.</summary>
        public void ResetForTest()
        {
            CancelMission(refund: false);
            RemoveEnemyFOB();
            phase = CampaignPhase.NotStarted;
            nextOpenTick = NotScheduled;
            target = lastTarget = null;
            operationName = null;
            stages.Clear();
            stageCosts.Clear();
            stageWonTicks.Clear();
            stage = pool = wins = 0;
            fobTile = PlanetTile.Invalid;
            garrisonFactor = 1f;
            history.Clear();
            redeployOrder = null;
            rotation = null;
            nextRotationTick = NotScheduled;
            rolledPawns.Clear();
        }

        public override string ToString() =>
            $"campaign {phase} '{operationName}' vs {target?.Name ?? "none"}, stage {stage + 1}/{stages.Count}, pool {pool}, unlocked {stageUnlocked}, mission {mission?.name ?? "none"}, wins {wins}";

        public void ExposeData()
        {
            Scribe_Values.Look(ref phase, "phase", CampaignPhase.NotStarted);
            Scribe_Values.Look(ref nextOpenTick, "nextOpenTick", NotScheduled);
            Scribe_Values.Look(ref nextTargetCheckTick, "nextTargetCheckTick", NotScheduled);
            Scribe_References.Look(ref target, "target");
            Scribe_References.Look(ref lastTarget, "lastTarget");
            Scribe_Values.Look(ref operationName, "operationName");
            Scribe_Collections.Look(ref stages, "stages", LookMode.Def);
            Scribe_Collections.Look(ref stageCosts, "stageCosts", LookMode.Value);
            Scribe_Collections.Look(ref stageWonTicks, "stageWonTicks", LookMode.Value);
            Scribe_Values.Look(ref stage, "stage");
            Scribe_Values.Look(ref pool, "pool");
            Scribe_Values.Look(ref stageUnlocked, "stageUnlocked");
            Scribe_References.Look(ref mission, "mission");
            Scribe_Values.Look(ref reofferTick, "reofferTick", NotScheduled);
            Scribe_References.Look(ref enemyFOB, "enemyFOB");
            Scribe_Values.Look(ref fobTile, "fobTile", PlanetTile.Invalid);
            Scribe_Values.Look(ref garrisonFactor, "garrisonFactor", 1f);
            Scribe_Values.Look(ref wins, "wins");
            Scribe_Collections.Look(ref history, "history", LookMode.Deep);
            Scribe_References.Look(ref redeployOrder, "redeployOrder");
            Scribe_References.Look(ref rotation, "rotation");
            Scribe_Values.Look(ref nextRotationTick, "nextRotationTick", NotScheduled);
            Scribe_Collections.Look(ref rolledPawns, "rolledPawns", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                stages ??= new List<QuestScriptDef>();
                stages.RemoveAll(s => s == null);
                // Saves from before variable-length tracks have no costs; their tracks were all full length.
                if (stageCosts == null || stageCosts.Count != stages.Count)
                    stageCosts = Def.CostsFor(stages.Count);
                stageWonTicks ??= new List<int>();
                history ??= new List<CampaignRecord>();
                rolledPawns ??= new HashSet<int>();
                if (phase == CampaignPhase.Active && stages.Count == 0)
                    phase = CampaignPhase.StandingDown;
            }
        }
    }
}
