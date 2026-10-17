using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>The presiding officer of a unit ritual. The acting commander may preside only where the ritual allows it.</summary>
    public class RitualRole_PMCOfficer : RitualRoleColonist
    {
        public bool allowActingCommander;

        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null,
            RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            if (!base.AppliesToPawn(p, out reason, selectedTarget, ritual, assignments, precept, skipReason))
                return false;
            if (!Membership.IsOfficer(p) && !(allowActingCommander && CommandState.IsActingCommander(p)))
            {
                if (!skipReason)
                    reason = "PMC_RitualRole_MustBeOfficer".Translate(p.Named("PAWN"));
                return false;
            }
            return true;
        }
    }

    /// <summary>A camp follower about to sign on. Every recruit in the ceremony needs a free command slot.</summary>
    public class RitualRole_EnlistCandidate : RitualRoleColonist
    {
        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null,
            RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            if (!base.AppliesToPawn(p, out reason, selectedTarget, ritual, assignments, precept, skipReason))
                return false;
            // Once the ritual is running the candidate was already checked; capacity is re-checked at the outcome.
            if (ritual != null)
                return true;
            AcceptanceReport canEnlist = Membership.CanEnlist(p);
            if (!canEnlist.Accepted)
            {
                if (!skipReason)
                    reason = canEnlist.Reason;
                return false;
            }
            int otherRecruits = 0;
            if (assignments != null)
            {
                foreach (Pawn other in assignments.AssignedPawns(id))
                {
                    if (other != p)
                        otherRecruits++;
                }
            }
            if (Capacity.Free() <= otherRecruits)
            {
                if (!skipReason)
                    reason = "PMC_RitualRole_NoFreeSlot".Translate();
                return false;
            }
            if (PMCMod.Settings.requireUniformToEnlist && !WearsIssuedApparel(p))
            {
                if (!skipReason)
                    reason = "PMC_RitualRole_NeedsUniform".Translate(p.Named("PAWN"));
                return false;
            }
            return true;
        }

        private static bool WearsIssuedApparel(Pawn p)
        {
            if (p.apparel == null)
                return false;
            foreach (Apparel apparel in p.apparel.WornApparel)
            {
                if (CompIssued.IsIssued(apparel))
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    /// A member with enough Performance for their next rank. Soldiers can be promoted by any presider; officers only
    /// by an officer at or above the target rank (otherwise HQ's promotion board has to do it).
    /// </summary>
    public class RitualRole_PromotionCandidate : RitualRoleColonist
    {
        public const string PresiderRoleId = "officer";

        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null,
            RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            if (!base.AppliesToPawn(p, out reason, selectedTarget, ritual, assignments, precept, skipReason))
                return false;
            if (ritual != null)
                return true;
            if (!Membership.IsMember(p) || !MembershipActions.CanBePromoted(p))
            {
                if (!skipReason)
                    reason = "PMC_RitualRole_NotEligibleForPromotion".Translate(p.Named("PAWN"));
                return false;
            }
            if (Membership.IsOfficer(p))
            {
                Pawn presider = assignments?.FirstAssignedPawn(PresiderRoleId);
                bool ok = presider != null ? MembershipActions.CanPresideOver(presider, p) : MembershipActions.AnyLocalPresiderFor(p);
                if (!ok)
                {
                    if (!skipReason)
                        reason = "PMC_RitualRole_PresiderOutranked".Translate(p.Named("PAWN"),
                            MembershipActions.NextPromotion(p).GetLabelCapFor(p).Named("RANK"));
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>A senior NCO nominated for a commission.</summary>
    public class RitualRole_CommissionCandidate : RitualRoleColonist
    {
        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null,
            RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            if (!base.AppliesToPawn(p, out reason, selectedTarget, ritual, assignments, precept, skipReason))
                return false;
            if (ritual != null)
                return true;
            AcceptanceReport report = MembershipActions.CanBeCommissioned(p);
            if (!report.Accepted)
            {
                if (!skipReason)
                    reason = report.Reason;
                return false;
            }
            return true;
        }
    }
}
