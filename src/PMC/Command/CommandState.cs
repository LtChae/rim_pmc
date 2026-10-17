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

        private Pawn actingCommander;
        private int overstretchSinceTick = NotOverstretched;
        private bool understrength;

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

        /// <summary>Moves the overstretch start back (tests, debug).</summary>
        public void BackdateOverstretch(int ticks)
        {
            if (overstretchSinceTick != NotOverstretched)
                overstretchSinceTick -= ticks;
        }

        // ---------------- effects ----------------

        public static float DrillDrainFactor => Current?.Understrength == true ? Tuning.understrengthDrillDrainFactor : 1f;

        public static float PlanFactor => Current?.Understrength == true ? Tuning.understrengthPlanFactor : 1f;

        public void ExposeData()
        {
            Scribe_References.Look(ref actingCommander, "actingCommander");
            Scribe_Values.Look(ref overstretchSinceTick, "overstretchSinceTick", NotOverstretched);
            Scribe_Values.Look(ref understrength, "understrength");
        }
    }
}
