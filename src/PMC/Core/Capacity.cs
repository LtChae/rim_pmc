using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Command capacity: the sum of command points of officers and NCOs present for duty, against the soldiers using them.
    /// A rank that provides command (officers, sergeants) doesn't use a slot itself.
    /// With no officers, the acting commander provides a few points in place of their own and doesn't use a slot.
    /// Enlistment is a hard cap; overstretch (CommandState) only happens when capacity drops.
    /// </summary>
    public static class Capacity
    {
        public static int Total()
        {
            Pawn acting = CommandState.Current?.ActingCommander;
            int total = 0;
            foreach (Pawn pawn in UnitPawns())
            {
                if (pawn != acting && ProvidesCommand(pawn) && Membership.CountsTowardCapacity(pawn))
                    total += CommandPoints(pawn);
            }
            if (acting != null)
                total += PMC_DefOf.PMC_Command.actingCommanderPoints;
            return total;
        }

        /// <summary>Command points straight from the pawn's rank: officers and sergeants have some.</summary>
        public static int RankCommandPoints(Pawn pawn) => Membership.RankInfo(Membership.RankOf(pawn))?.commandPoints ?? 0;

        /// <summary>Whether this member's rank provides command, so they don't use a slot themselves.</summary>
        public static bool ProvidesCommand(Pawn pawn) => Membership.IsMember(pawn) && RankCommandPoints(pawn) > 0;

        /// <summary>A member's points: from rank, plus a bonus for an officer with a strong Social skill.</summary>
        public static int CommandPoints(Pawn pawn)
        {
            int points = RankCommandPoints(pawn);
            CommandDef tuning = PMC_DefOf.PMC_Command;
            if (points > 0 && Membership.IsOfficer(pawn) && (pawn.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) >= tuning.socialBonusThreshold)
                points += tuning.socialBonusPoints;
            return points;
        }

        public static int Used()
        {
            Pawn acting = CommandState.Current?.ActingCommander;
            int used = 0;
            foreach (Pawn pawn in UnitPawns())
            {
                if (pawn != acting && Membership.IsSoldier(pawn) && !ProvidesCommand(pawn) && Membership.CountsTowardCapacity(pawn))
                    used++;
            }
            return used;
        }

        public static int Free() => Total() - Used();

        public static bool HasFreeSlot() => Free() > 0;

        /// <summary>Soldiers beyond capacity (only after officers are lost).</summary>
        public static int Excess() => System.Math.Max(0, Used() - Total());

        private static IEnumerable<Pawn> UnitPawns()
        {
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i].RaceProps.Humanlike)
                    yield return pawns[i];
            }
        }
    }
}
