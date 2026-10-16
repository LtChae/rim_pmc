using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Enlistment: the candidate signs on as a private (or is reinstated at a stored rank).
    /// Quality picks the recruit's thought: a good ceremony makes them proud to serve.
    /// </summary>
    public class RitualOutcomeEffectWorker_Enlist : RitualOutcomeEffectWorker_FromQuality
    {
        public const string CandidateRoleId = "candidate";

        public RitualOutcomeEffectWorker_Enlist()
        {
        }

        public RitualOutcomeEffectWorker_Enlist(RitualOutcomeEffectDef def) : base(def)
        {
        }

        protected override void ApplyExtraOutcome(Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual,
            RitualOutcomePossibility outcome, out string extraOutcomeDesc, ref LookTargets letterLookTargets)
        {
            extraOutcomeDesc = null;
            Pawn candidate = jobRitual.PawnWithRole(CandidateRoleId);
            if (candidate == null || candidate.Dead)
                return;

            AcceptanceReport canEnlist = Membership.CanEnlist(candidate);
            if (!canEnlist.Accepted || !Capacity.HasFreeSlot())
            {
                extraOutcomeDesc = "PMC_EnlistFailed".Translate(candidate.Named("PAWN"),
                    (canEnlist.Accepted ? "PMC_RitualRole_NoFreeSlot".Translate().Resolve() : canEnlist.Reason).Named("REASON"));
                return;
            }

            MembershipActions.Enlist(candidate);
            ThoughtDef thought = outcome.Positive ? PMC_DefOf.PMC_ProudToServe : PMC_DefOf.PMC_SignedThePapers;
            candidate.needs?.mood?.thoughts?.memories?.TryGainMemory(thought);
            letterLookTargets = candidate;
            extraOutcomeDesc = "PMC_EnlistSucceeded".Translate(candidate.Named("PAWN"),
                Membership.RankOf(candidate).GetLabelCapFor(candidate).Named("RANK"));
        }
    }
}
