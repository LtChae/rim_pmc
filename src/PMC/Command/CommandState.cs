using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Chain-of-command state: who stands in as acting commander, and how long the unit has been overstretched.
    /// Owned and saved by PMCGameComponent, updated by its sweep. Effects read the cached flags, so hot paths
    /// (Drill drain, plan strength) never recount the unit.
    /// </summary>
    public class CommandState : IExposable
    {
        public const int NotOverstretched = -1;
        public const int NotScheduled = -1;

        private Pawn actingCommander;
        private int overstretchSinceTick = NotOverstretched;
        private bool understrength;
        private int replacementDueTick = NotScheduled;
        private Quest pendingReplacement;
        private int nextRecruitTick = NotScheduled;
        private int lastBoardRequestTick = NotScheduled;
        private int colorsDueTick = NotScheduled;

        public static CommandState Current => PMCGameComponent.Instance?.Command;

        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        /// <summary>The acting commander, if the pick is still valid right now.</summary>
        public Pawn ActingCommander => IsValidActingCommander(actingCommander) ? actingCommander : null;

        public bool Overstretched => overstretchSinceTick != NotOverstretched;

        /// <summary>Overstretched for longer than the grace period: the penalties apply.</summary>
        public bool Understrength => understrength;

        public int GraceTicksLeft => Overstretched
            ? System.Math.Max(0, overstretchSinceTick + GraceTicks - Find.TickManager.TicksGame)
            : 0;

        private static int GraceTicks => (int)(Tuning.overstretchGraceDays * GenDate.TicksPerDay);

        public static bool IsActingCommander(Pawn pawn) => pawn != null && Current?.ActingCommander == pawn;

        // ---------------- acting commander ----------------

        private static bool AnyOfficerOnDuty()
        {
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (Membership.IsOfficer(pawns[i]) && Membership.CountsTowardCapacity(pawns[i]))
                    return true;
            }
            return false;
        }

        private static bool Qualifies(Pawn pawn)
        {
            if (!Membership.IsSoldier(pawn) || !Membership.CountsTowardCapacity(pawn))
                return false;
            RoyalTitleDef rank = Membership.RankOf(pawn);
            return rank != null && rank.seniority >= Tuning.actingCommanderMinRank.seniority;
        }

        private static bool IsValidActingCommander(Pawn pawn) => pawn != null && Qualifies(pawn) && !AnyOfficerOnDuty();

        /// <summary>The most senior qualifying NCO, Social breaking ties.</summary>
        private static Pawn PickActingCommander()
        {
            Pawn best = null;
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (!Qualifies(pawn))
                    continue;
                if (best == null || Better(pawn, best))
                    best = pawn;
            }
            return best;
        }

        private static bool Better(Pawn a, Pawn b)
        {
            int sa = Membership.RankOf(a).seniority, sb = Membership.RankOf(b).seniority;
            if (sa != sb)
                return sa > sb;
            return (a.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) > (b.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0);
        }

        // ---------------- upkeep ----------------

        /// <summary>Re-picks the acting commander and re-evaluates overstretch. Called from the sweep.</summary>
        public void Update()
        {
            Pawn previous = actingCommander;
            if (AnyOfficerOnDuty())
                actingCommander = null;
            else if (!IsValidActingCommander(actingCommander))
                actingCommander = PickActingCommander();
            if (actingCommander != previous)
                OnActingCommanderChanged(previous, actingCommander);
            if (actingCommander != null && actingCommander.health != null && !actingCommander.health.hediffSet.HasHediff(PMC_DefOf.PMC_ActingCommander))
                actingCommander.health.AddHediff(PMC_DefOf.PMC_ActingCommander);

            int now = Find.TickManager.TicksGame;
            if (Capacity.Excess() > 0)
            {
                if (overstretchSinceTick == NotOverstretched)
                    overstretchSinceTick = now;
            }
            else
            {
                overstretchSinceTick = NotOverstretched;
            }
            bool was = understrength;
            understrength = Overstretched && now >= overstretchSinceTick + GraceTicks;
            if (understrength && !was && Verse.Current.ProgramState == ProgramState.Playing)
                Find.LetterStack.ReceiveLetter("PMC_UnderstrengthLabel".Translate(), "PMC_UnderstrengthText".Translate(), LetterDefOf.NegativeEvent);

            UpdateReplacementOfficer(now);
            UpdateRecruits(now);
            UpdateColors(now);
        }

        private static void OnActingCommanderChanged(Pawn previous, Pawn now)
        {
            if (Verse.Current.ProgramState != ProgramState.Playing)
                return;
            if (now != null)
            {
                Find.LetterStack.ReceiveLetter("PMC_ActingCommanderLabel".Translate(),
                    "PMC_ActingCommanderText".Translate(now.Named("PAWN"), Tuning.actingCommanderPoints.Named("POINTS")),
                    LetterDefOf.NeutralEvent, now);
            }
            PMCMod.Debug($"acting commander: {previous?.LabelShort ?? "none"} -> {now?.LabelShort ?? "none"}");
        }

        // ---------------- replacements ----------------

        /// <summary>When HQ will offer a replacement officer, or NotScheduled.</summary>
        public int ReplacementDueTick => replacementDueTick;

        public Quest PendingReplacement => pendingReplacement;

        /// <summary>
        /// With no officer on duty, HQ is guaranteed to offer a replacement within the window. Letting the offer lapse
        /// costs standing, and HQ tries again. While understrength with officers present, HQ may offer one anyway.
        /// </summary>
        private void UpdateReplacementOfficer(int now)
        {
            if (pendingReplacement != null)
            {
                switch (pendingReplacement.State)
                {
                    case QuestState.NotYetAccepted:
                    case QuestState.Ongoing:
                        return;
                    case QuestState.EndedOfferExpired:
                        Standing.Penalize(Tuning.penaltyRefusedReplacement, "PMC_StandingReason_RefusedOfficer");
                        break;
                }
                pendingReplacement = null;
            }

            if (AnyOfficerOnDuty())
            {
                replacementDueTick = NotScheduled;
                float chance = Tuning.understrengthOfficerChancePerDay * PMCGameComponent.SweepInterval / GenDate.TicksPerDay;
                if (understrength && Rand.Chance(chance))
                    pendingReplacement = Replacements.OfferReplacementOfficer();
                return;
            }
            if (replacementDueTick == NotScheduled)
            {
                replacementDueTick = now + (int)(Tuning.replacementOfficerWindowDays.RandomInRange * GenDate.TicksPerDay);
                return;
            }
            if (now < replacementDueTick)
                return;
            pendingReplacement = Replacements.OfferReplacementOfficer();
            // If the offer could not be made, try again in a few hours rather than breaking the guarantee.
            replacementDueTick = pendingReplacement != null ? NotScheduled : now + GenDate.TicksPerHour * 6;
        }

        /// <summary>Days between recruit deliveries, shortened by a Personnel Requests plan.</summary>
        private static int RecruitIntervalTicks() => (int)(Tuning.recruitIntervalDays.RandomInRange * PlanManager.RecruitIntervalFactor() * GenDate.TicksPerDay);

        /// <summary>While the unit has free slots and good standing, HQ now and then sends raw recruits to fill them.</summary>
        private void UpdateRecruits(int now)
        {
            if (nextRecruitTick == NotScheduled)
            {
                nextRecruitTick = now + RecruitIntervalTicks();
                return;
            }
            if (now < nextRecruitTick)
                return;
            nextRecruitTick = now + RecruitIntervalTicks();
            int free = Capacity.Free();
            bool commanded = AnyOfficerOnDuty() || ActingCommander != null;
            if (free > 0 && commanded && Standing.Value >= Tuning.recruitMinStanding)
                Replacements.SendRecruits(System.Math.Min(free, Tuning.recruitMaxPerDelivery));
        }

        // ---------------- unit colors ----------------

        /// <summary>When HQ will drop a replacement set of colors, or NotScheduled.</summary>
        public int ColorsDueTick => colorsDueTick;

        /// <summary>HQ sends a new set of colors within the replacement window, unless one is already on the way.</summary>
        public void ScheduleColorsReplacement()
        {
            if (colorsDueTick == NotScheduled)
                colorsDueTick = Find.TickManager.TicksGame + (int)(Tuning.colorsReplacementDays.RandomInRange * GenDate.TicksPerDay);
        }

        /// <summary>Makes a scheduled replacement due now (tests, debug).</summary>
        public void ForceColorsDue()
        {
            if (colorsDueTick != NotScheduled)
                colorsDueTick = Find.TickManager.TicksGame;
        }

        /// <summary>
        /// One set per unit. A unit without colors (destroyed, or left behind on an abandoned map) gets a replacement;
        /// if a set turns up before it's due (the founding officer's, a reinstalled one), HQ sends nothing.
        /// </summary>
        public void UpdateColors(int now)
        {
            bool held = UnitColors.HeldByUnit();
            if (held)
            {
                colorsDueTick = NotScheduled;
                return;
            }
            if (colorsDueTick == NotScheduled)
            {
                ScheduleColorsReplacement();
                return;
            }
            if (now < colorsDueTick)
                return;
            // No home map to drop on: try again in a few hours.
            colorsDueTick = UnitColors.DeliverReplacement() ? NotScheduled : now + GenDate.TicksPerHour * 6;
        }

        // ---------------- promotion board ----------------

        public int BoardCooldownTicksLeft => lastBoardRequestTick == NotScheduled
            ? 0
            : System.Math.Max(0, lastBoardRequestTick + (int)(Tuning.boardCooldownDays * GenDate.TicksPerDay) - Find.TickManager.TicksGame);

        public void Notify_BoardRequested() => lastBoardRequestTick = Find.TickManager.TicksGame;

        /// <summary>Clears the board cooldown (tests, debug).</summary>
        public void ResetBoardCooldown() => lastBoardRequestTick = NotScheduled;

        /// <summary>
        /// Counts an officer delivery started elsewhere (the founding officer) as the pending replacement, so the
        /// zero-officer guarantee waits for it instead of offering a second officer.
        /// </summary>
        public void SetPendingReplacement(Quest quest)
        {
            pendingReplacement = quest;
            replacementDueTick = NotScheduled;
        }

        /// <summary>Makes the guaranteed replacement offer due now (tests, debug).</summary>
        public void ForceReplacementDue() => replacementDueTick = Find.TickManager.TicksGame;

        /// <summary>Moves the overstretch start back (tests, debug).</summary>
        public void BackdateOverstretch(int ticks)
        {
            if (overstretchSinceTick != NotOverstretched)
                overstretchSinceTick -= ticks;
        }

        // ---------------- effects ----------------

        public static float DrillDrainFactor => Current?.Understrength == true ? Tuning.understrengthDrillDrainFactor : 1f;

        /// <summary>Plan upkeep multiplier: plans cost more staff work while the command is understrength.</summary>
        public static float PlanUpkeepFactor => Current?.Understrength == true ? Tuning.understrengthPlanUpkeepFactor : 1f;

        public void ExposeData()
        {
            Scribe_References.Look(ref actingCommander, "actingCommander");
            Scribe_Values.Look(ref overstretchSinceTick, "overstretchSinceTick", NotOverstretched);
            Scribe_Values.Look(ref understrength, "understrength");
            Scribe_Values.Look(ref replacementDueTick, "replacementDueTick", NotScheduled);
            Scribe_References.Look(ref pendingReplacement, "pendingReplacement");
            Scribe_Values.Look(ref nextRecruitTick, "nextRecruitTick", NotScheduled);
            Scribe_Values.Look(ref lastBoardRequestTick, "lastBoardRequestTick", NotScheduled);
            Scribe_Values.Look(ref colorsDueTick, "colorsDueTick", NotScheduled);
        }
    }
}
