using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Officer capacity: the sum of command points of officers present for duty, against the soldiers using them.
    /// With no officers, the acting commander provides a few points and doesn't use a slot.
    /// Enlistment is a hard cap; overstretch (CommandState) only happens when capacity drops.
    /// </summary>
    public static class Capacity
    {
        public static int Total()
        {
            int total = 0;
            foreach (Pawn pawn in UnitPawns())
            {
                if (Membership.IsOfficer(pawn) && Membership.CountsTowardCapacity(pawn))
                    total += CommandPoints(pawn);
            }
            if (CommandState.Current?.ActingCommander != null)
                total += PMC_DefOf.PMC_Command.actingCommanderPoints;
            return total;
        }

        /// <summary>An officer's points: from rank, plus a bonus for a strong Social skill.</summary>
        public static int CommandPoints(Pawn officer)
        {
            int points = Membership.RankInfo(Membership.RankOf(officer))?.commandPoints ?? 0;
            CommandDef tuning = PMC_DefOf.PMC_Command;
            if (points > 0 && (officer.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) >= tuning.socialBonusThreshold)
                points += tuning.socialBonusPoints;
            return points;
        }

        public static int Used()
        {
            Pawn acting = CommandState.Current?.ActingCommander;
            int used = 0;
            foreach (Pawn pawn in UnitPawns())
            {
                if (pawn != acting && Membership.IsSoldier(pawn) && Membership.CountsTowardCapacity(pawn))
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
