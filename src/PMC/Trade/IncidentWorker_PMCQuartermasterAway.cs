using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Fortunes of war: HQ calls the Quartermaster away for a few days. Its ship leaves orbit at once and comes back,
    /// restocked, when the absence ends (Quartermaster.EnsureAll).
    /// </summary>
    public class IncidentWorker_PMCQuartermasterAway : IncidentWorker
    {
        private static readonly IntRange AwayDays = new IntRange(3, 8);

        private static readonly string[] Reasons =
        {
            "PMC_QuartermasterAwayReason_Depot",
            "PMC_QuartermasterAwayReason_Convoy",
            "PMC_QuartermasterAwayReason_Repairs"
        };

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            PMCGameComponent comp = PMCGameComponent.Instance;
            return ServiceContract.Signed && comp != null && !comp.QuartermasterAway
                && Find.Maps.Any(m => Quartermaster.ShipOver(m) != null);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            PMCGameComponent comp = PMCGameComponent.Instance;
            if (comp == null)
                return false;
            int ticks = AwayDays.RandomInRange * GenDate.TicksPerDay;
            comp.SendQuartermasterAway(ticks);
            Quartermaster.RecallAllSilently();
            SendStandardLetter(parms, LookTargets.Invalid,
                Reasons.RandomElement().Translate().Named("REASON"), ticks.ToStringTicksToPeriod().Named("DURATION"));
            return true;
        }
    }
}
