using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Fortunes of war: the next scheduled supply drop won't arrive. The letter says why, and when the drop comes due
    /// a reminder replaces it. Nothing is lost for good, since the drop after tops the unit up to its entitlement.
    /// </summary>
    public class IncidentWorker_PMCSupplyDropLost : IncidentWorker
    {
        private static readonly string[] Reasons =
        {
            "PMC_SupplyLossReason_ShotDown",
            "PMC_SupplyLossReason_Diverted",
            "PMC_SupplyLossReason_LaunchFault",
            "PMC_SupplyLossReason_Paperwork"
        };

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            PMCGameComponent comp = PMCGameComponent.Instance;
            return ServiceContract.Signed && comp != null && !comp.NextDropLost
                && Find.Maps.Any(m => m.IsPlayerHome && SupplyDrops.Beacon(m) != null);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            PMCGameComponent comp = PMCGameComponent.Instance;
            if (comp == null)
                return false;
            string reason = Reasons.RandomElement();
            comp.MarkNextDropLost(reason);
            Map map = parms.target as Map;
            Building beacon = map != null ? SupplyDrops.Beacon(map) : null;
            SendStandardLetter(parms, beacon != null ? new LookTargets(beacon) : LookTargets.Invalid,
                reason.Translate().Named("REASON"), System.Math.Max(0, comp.TicksUntilSupply).ToStringTicksToPeriod().Named("DUE"));
            return true;
        }
    }
}
