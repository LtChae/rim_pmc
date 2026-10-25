using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Shows while the unit has more soldiers than its officers can command: first the grace period, then the penalties.</summary>
    public class Alert_CommandUnderstrength : Alert
    {
        public Alert_CommandUnderstrength()
        {
            defaultPriority = AlertPriority.High;
        }

        public override string GetLabel()
        {
            CommandState state = CommandState.Current;
            return state != null && state.Understrength ? "PMC_AlertUnderstrength".Translate() : "PMC_AlertOverstretched".Translate();
        }

        public override AlertReport GetReport()
        {
            CommandState state = CommandState.Current;
            return state != null && state.Overstretched;
        }

        public override TaggedString GetExplanation()
        {
            CommandState state = CommandState.Current;
            CommandDef tuning = PMC_DefOf.PMC_Command;
            string counts = "PMC_AlertCommandCounts".Translate(Capacity.Used().Named("USED"), Capacity.Total().Named("TOTAL"));
            if (state != null && state.Understrength)
            {
                return "PMC_AlertUnderstrengthDesc".Translate(counts.Named("COUNTS"),
                    tuning.understrengthDrillDrainFactor.ToStringPercent("0").Named("DRAIN"),
                    tuning.understrengthPlanUpkeepFactor.ToStringPercent("0").Named("PLANS"));
            }
            return "PMC_AlertOverstretchedDesc".Translate(counts.Named("COUNTS"),
                (state?.GraceTicksLeft ?? 0).ToStringTicksToPeriod().Named("LEFT"));
        }
    }
}
