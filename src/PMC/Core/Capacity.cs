using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Officer capacity: the sum of command points of officers present for duty, against the soldiers using them.
    /// Phase 1 is the hard cap only; overstretch and acting command come later.
    /// </summary>
    public static class Capacity
    {
        public static int Total()
        {
            int total = 0;
            foreach (Pawn pawn in UnitPawns())
            {
                if (Membership.IsOfficer(pawn) && Membership.CountsTowardCapacity(pawn))
                    total += Membership.RankInfo(Membership.RankOf(pawn))?.commandPoints ?? 0;
            }
            return total;
        }

        public static int Used()
        {
            int used = 0;
            foreach (Pawn pawn in UnitPawns())
            {
                if (Membership.IsSoldier(pawn) && Membership.CountsTowardCapacity(pawn))
                    used++;
            }
            return used;
        }

        public static int Free() => Total() - Used();

        public static bool HasFreeSlot() => Free() > 0;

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
