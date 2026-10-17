using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Commissioning: the candidate becomes a second lieutenant, paying the commission's Performance cost.</summary>
    public class RitualOutcomeEffectWorker_Commission : RitualOutcomeEffectWorker_FromQuality
    {
        public const string CandidateRoleId = "candidate";

        public RitualOutcomeEffectWorker_Commission()
        {
        }

        public RitualOutcomeEffectWorker_Commission(RitualOutcomeEffectDef def) : base(def)
        {
        }

        protected override void ApplyExtraOutcome(Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual,
            RitualOutcomePossibility outcome, out string extraOutcomeDesc, ref LookTargets letterLookTargets)
        {
            var report = new StringBuilder();
            var commissioned = new List<Pawn>();
            ThoughtDef thought = outcome.Positive ? PMC_DefOf.PMC_CommissionedProud : PMC_DefOf.PMC_Commissioned;
            foreach (Pawn candidate in jobRitual.assignments.AssignedPawns(CandidateRoleId))
            {
                if (candidate == null || candidate.Dead)
                    continue;
                AcceptanceReport can = MembershipActions.CanBeCommissioned(candidate);
                if (!can.Accepted || !MembershipActions.Commission(candidate))
                {
                    report.AppendInNewLine("PMC_CommissionFailed".Translate(candidate.Named("PAWN"), (can.Reason ?? "?").Named("REASON")).Resolve());
                    continue;
                }
                candidate.needs?.mood?.thoughts?.memories?.TryGainMemory(thought);
                commissioned.Add(candidate);
                report.AppendInNewLine("PMC_CommissionSucceeded".Translate(candidate.Named("PAWN"),
                    Membership.RankOf(candidate).GetLabelCapFor(candidate).Named("RANK"), Capacity.CommandPoints(candidate).Named("POINTS")).Resolve());
            }
            if (commissioned.Count > 0)
                letterLookTargets = new LookTargets(commissioned);
            extraOutcomeDesc = report.Length > 0 ? report.ToString() : null;
        }
    }
}
