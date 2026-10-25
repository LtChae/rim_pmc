using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>The promotion board sits at the unit colors, and only while HQ's senior officer is there waiting.</summary>
    public class RitualObligationTargetWorker_BoardWaiting : RitualObligationTargetWorker_UnitColors
    {
        public RitualObligationTargetWorker_BoardWaiting()
        {
        }

        public RitualObligationTargetWorker_BoardWaiting(RitualObligationTargetFilterDef def) : base(def)
        {
        }

        protected override RitualTargetUseReport CanUseTargetInternal(TargetInfo target, RitualObligation obligation)
        {
            RitualTargetUseReport report = base.CanUseTargetInternal(target, obligation);
            if (!report.canUse)
                return report;
            if (Board.WaitingVisit(target.Map) == null)
                return "PMC_BoardNotWaiting".Translate();
            return true;
        }
    }

    /// <summary>An officer the visiting board can promote.</summary>
    public class RitualRole_BoardCandidate : RitualRoleColonist
    {
        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null,
            RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            if (!base.AppliesToPawn(p, out reason, selectedTarget, ritual, assignments, precept, skipReason))
                return false;
            if (ritual != null)
                return true;
            if (!Board.CanPromote(Board.WaitingVisit(selectedTarget.Map ?? p.MapHeld), p))
            {
                if (!skipReason)
                    reason = "PMC_RitualRole_NotBoardCandidate".Translate(p.Named("PAWN"));
                return false;
            }
            return true;
        }
    }

    /// <summary>The board promotes every assigned officer it outranks, then the visitor flies home.</summary>
    public class RitualOutcomeEffectWorker_Board : RitualOutcomeEffectWorker_FromQuality
    {
        public const string CandidateRoleId = "candidate";

        public RitualOutcomeEffectWorker_Board()
        {
        }

        public RitualOutcomeEffectWorker_Board(RitualOutcomeEffectDef def) : base(def)
        {
        }

        protected override void ApplyExtraOutcome(Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual,
            RitualOutcomePossibility outcome, out string extraOutcomeDesc, ref LookTargets letterLookTargets)
        {
            extraOutcomeDesc = Apply(jobRitual.Map, jobRitual.assignments.AssignedPawns(CandidateRoleId), outcome.Positive, out List<Pawn> promoted);
            if (promoted.Count > 0)
                letterLookTargets = new LookTargets(promoted);
        }

        /// <summary>Promotes the candidates the board can promote and dismisses the board. Returns the report.</summary>
        public static string Apply(Map map, IEnumerable<Pawn> candidates, bool proud, out List<Pawn> promoted)
        {
            promoted = new List<Pawn>();
            LordJob_PMCBoardVisit visit = Board.WaitingVisit(map);
            var report = new StringBuilder();
            foreach (Pawn candidate in candidates)
            {
                if (candidate == null || candidate.Dead || !Board.CanPromote(visit, candidate) || !MembershipActions.Promote(candidate))
                    continue;
                promoted.Add(candidate);
                candidate.needs?.mood?.thoughts?.memories?.TryGainMemory(proud ? PMC_DefOf.PMC_PromotedProud : PMC_DefOf.PMC_Promoted);
                report.AppendInNewLine("  - " + "PMC_PromotedLine".Translate(candidate.Named("PAWN"),
                    Membership.RankOf(candidate).GetLabelCapFor(candidate).Named("RANK")).Resolve());
            }
            visit?.FinishBoard();
            PMCGameComponent.Instance?.ForgetPromotionNotices(promoted);
            return promoted.Count == 0 ? "PMC_PromotionNobody".Translate().Resolve() : "PMC_PromotionSummary".Translate() + "\n" + report;
        }
    }
}
