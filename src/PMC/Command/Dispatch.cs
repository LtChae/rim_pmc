using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Pawns HQ sends to the unit already hold their rank. They carry a hidden marker until they join; any other
    /// pawn joining with a PMC rank (a recruited visitor, say) loses it, because only PMC routes keep status.
    /// </summary>
    public static class Dispatch
    {
        private static readonly SkillDef[] CombatSkills = { SkillDefOf.Shooting, SkillDefOf.Melee };

        /// <summary>Gives the pawn its rank and the marker. Optionally caps combat skills (raw recruits).</summary>
        public static void Prepare(Pawn pawn, RoyalTitleDef rank, int maxCombatSkill = -1)
        {
            if (pawn?.royalty == null || rank == null)
                return;
            MembershipActions.SetRank(pawn, rank);
            if (pawn.health != null && !IsDispatched(pawn))
                pawn.health.AddHediff(PMC_DefOf.PMC_Dispatched);
            if (maxCombatSkill >= 0 && pawn.skills != null)
            {
                foreach (SkillDef skill in CombatSkills)
                {
                    SkillRecord record = pawn.skills.GetSkill(skill);
                    if (record != null && record.Level > maxCombatSkill)
                        record.Level = maxCombatSkill;
                }
            }
        }

        public static bool IsDispatched(Pawn pawn) => pawn?.health?.hediffSet.HasHediff(PMC_DefOf.PMC_Dispatched) == true;

        /// <summary>Called when a pawn joins the player from another faction (or none).</summary>
        public static void OnJoinedPlayer(Pawn pawn)
        {
            if (Membership.RankOf(pawn) == null)
                return;
            Hediff marker = pawn.health?.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_Dispatched);
            if (marker != null)
            {
                pawn.health.RemoveHediff(marker);
                PMCMod.Debug($"{pawn} joined as dispatched {Membership.RankOf(pawn).defName}");
                return;
            }
            MembershipActions.SetRank(pawn, null);
            PMCMod.Debug($"{pawn} joined by a non-PMC route; rank removed");
        }
    }
}
