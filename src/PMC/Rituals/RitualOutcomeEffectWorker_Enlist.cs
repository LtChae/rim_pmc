using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Enlistment: every recruit signs on as a private (or is reinstated at a stored rank), while command slots last.
    /// Quality picks the recruits' thought: a good ceremony makes them proud to serve.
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

        /// <summary>Starting Drill for a first-time recruit: a better ceremony sends them out sharper.</summary>
        public const float SeedBase = 0.15f;
        public const float SeedPerQuality = 0.35f;

        private float lastQuality;

        public static float DrillSeed(float quality) => SeedBase + SeedPerQuality * UnityEngine.Mathf.Clamp01(quality);

        public override void Apply(float progress, Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual)
        {
            lastQuality = GetQuality(jobRitual, progress);
            base.Apply(progress, totalPresence, jobRitual);
        }

        protected override void ApplyExtraOutcome(Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual,
            RitualOutcomePossibility outcome, out string extraOutcomeDesc, ref LookTargets letterLookTargets)
        {
            var enlisted = new List<Pawn>();
            var report = new StringBuilder();
            ThoughtDef thought = outcome.Positive ? PMC_DefOf.PMC_ProudToServe : PMC_DefOf.PMC_SignedThePapers;
            foreach (Pawn candidate in jobRitual.assignments.AssignedPawns(CandidateRoleId))
            {
                if (candidate == null || candidate.Dead)
                    continue;
                AcceptanceReport canEnlist = Membership.CanEnlist(candidate);
                if (!canEnlist.Accepted || !Capacity.HasFreeSlot())
                {
                    string reason = canEnlist.Accepted ? "PMC_RitualRole_NoFreeSlot".Translate().Resolve() : canEnlist.Reason;
                    report.AppendInNewLine("PMC_EnlistFailed".Translate(candidate.Named("PAWN"), reason.Named("REASON")).Resolve());
                    continue;
                }
                bool firstTime = PMCGameComponent.Instance?.PeekDischargeRecord(candidate) == null;
                MembershipActions.Enlist(candidate);
                if (firstTime)
                    DrillRules.SetLevel(candidate, DrillSeed(lastQuality));
                candidate.needs?.mood?.thoughts?.memories?.TryGainMemory(thought);
                enlisted.Add(candidate);
                report.AppendInNewLine("PMC_EnlistSucceeded".Translate(candidate.Named("PAWN"),
                    Membership.RankOf(candidate).GetLabelCapFor(candidate).Named("RANK")).Resolve());
            }
            if (enlisted.Count > 0)
                letterLookTargets = new LookTargets(enlisted);
            extraOutcomeDesc = report.Length > 0 ? report.ToString() : null;
        }
    }
}
