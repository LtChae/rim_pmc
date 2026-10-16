using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Batched promotion parade: every assigned candidate who is still eligible goes up one rank.</summary>
    public class RitualOutcomeEffectWorker_Promote : RitualOutcomeEffectWorker_FromQuality
    {
        public const string CandidateRoleId = "candidate";

        public RitualOutcomeEffectWorker_Promote()
        {
        }

        public RitualOutcomeEffectWorker_Promote(RitualOutcomeEffectDef def) : base(def)
        {
        }

        protected override void ApplyExtraOutcome(Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual,
            RitualOutcomePossibility outcome, out string extraOutcomeDesc, ref LookTargets letterLookTargets)
        {
            var promoted = new List<Pawn>();
            var report = new StringBuilder();
            foreach (Pawn candidate in jobRitual.assignments.AssignedPawns(CandidateRoleId))
            {
                if (candidate == null || candidate.Dead || !Membership.IsSoldier(candidate))
                    continue;
                if (!MembershipActions.Promote(candidate))
                    continue;
                promoted.Add(candidate);
                ThoughtDef thought = outcome.Positive ? PMC_DefOf.PMC_PromotedProud : PMC_DefOf.PMC_Promoted;
                candidate.needs?.mood?.thoughts?.memories?.TryGainMemory(thought);
                report.AppendInNewLine("  - " + "PMC_PromotedLine".Translate(candidate.Named("PAWN"),
                    Membership.RankOf(candidate).GetLabelCapFor(candidate).Named("RANK")).Resolve());
            }

            if (promoted.Count == 0)
            {
                extraOutcomeDesc = "PMC_PromotionNobody".Translate();
                return;
            }
            letterLookTargets = new LookTargets(promoted);
            extraOutcomeDesc = "PMC_PromotionSummary".Translate() + "\n" + report;
            PMCGameComponent.Instance?.ForgetPromotionNotices(promoted);
        }
    }
}
