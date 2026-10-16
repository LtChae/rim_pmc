using Verse;

namespace PMC
{
    /// <summary>Automatic discharges for status edge cases (see the design's edge-case table).</summary>
    public static class StatusRules
    {
        public static void Enforce(Pawn pawn)
        {
            if (pawn == null || Membership.RankOf(pawn) == null || pawn.Faction == null || !pawn.Faction.IsPlayer)
                return;
            if (pawn.IsSlave)
            {
                MembershipActions.DischargeDishonorable(pawn);
                SendDischargeLetter(pawn, honorable: false);
            }
            else if (pawn.IsMutant)
            {
                MembershipActions.DischargeHonorable(pawn);
                SendDischargeLetter(pawn, honorable: true);
            }
        }

        private static void SendDischargeLetter(Pawn pawn, bool honorable)
        {
            if (Current.ProgramState != ProgramState.Playing)
                return;
            string key = honorable ? "PMC_AutoDischargeHonorable" : "PMC_AutoDischargeDishonorable";
            Messages.Message((key + "Text").Translate(pawn.Named("PAWN")), pawn, RimWorld.MessageTypeDefOf.NeutralEvent);
        }
    }
}
