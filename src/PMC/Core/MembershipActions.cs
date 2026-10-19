using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Every change of PMC status goes through here.</summary>
    public static class MembershipActions
    {
        /// <summary>
        /// True while our own code changes a PMC title. Vanilla paths that would change one on their own
        /// (favor-triggered updates, award workers) are blocked while this is false.
        /// </summary>
        public static bool ChangingTitle { get; private set; }

        private static void Guarded(Action action)
        {
            bool previous = ChangingTitle;
            ChangingTitle = true;
            try
            {
                action();
            }
            finally
            {
                ChangingTitle = previous;
            }
        }

        /// <summary>Makes a follower a member. Reinstates a stored rank after an honorable discharge.</summary>
        public static void Enlist(Pawn pawn, RoyalTitleDef rank = null)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc == null || pawn?.royalty == null)
                return;
            DischargeRecord record = PMCGameComponent.Instance?.TakeDischargeRecord(pawn);
            RoyalTitleDef target = rank ?? record?.rank ?? PMC_DefOf.PMC_Private;

            Guarded(() => pawn.royalty.SetTitle(pmc, target, grantRewards: false, rewardsOnlyForNewestTitle: false, sendLetter: false));
            if (record != null && rank == null && record.performance > 0)
                pawn.royalty.SetFavor(pmc, record.performance, notifyOnFavorChanged: false);
            PMCMod.Debug($"enlisted {pawn} as {target.defName}{(record != null ? " (reinstated)" : "")}");
        }

        /// <summary>
        /// Directly sets a rank (scenario start, commissions) in the employer, or in <paramref name="company"/> (a
        /// company leader). Pays out nothing for skipped ranks.
        /// </summary>
        public static void SetRank(Pawn pawn, RoyalTitleDef rank, Faction company = null)
        {
            Faction pmc = company ?? PMCFaction.Faction;
            if (pmc == null || pawn?.royalty == null)
                return;
            Guarded(() => pawn.royalty.SetTitle(pmc, rank, grantRewards: false, rewardsOnlyForNewestTitle: false, sendLetter: false));
        }

        /// <summary>The rank a promotion would give, or null if none is possible without a commission.</summary>
        public static RoyalTitleDef NextPromotion(Pawn pawn)
        {
            Faction pmc = PMCFaction.Faction;
            RoyalTitleDef current = Membership.RankOf(pawn);
            if (pmc == null || current == null)
                return null;
            RoyalTitleDef next = current.GetNextTitle(pmc);
            if (next == null)
                return null;
            // The gate: stepping from the enlisted track into the officer track is a commission, never a promotion.
            if (Membership.IsEnlistedRank(current) && Membership.IsOfficerRank(next))
                return null;
            return next;
        }

        /// <summary>True when the pawn has a next rank and enough Performance to pay for it.</summary>
        public static bool CanBePromoted(Pawn pawn)
        {
            RoyalTitleDef next = NextPromotion(pawn);
            return next != null && pawn.royalty.GetFavor(PMCFaction.Faction) >= next.favorCost;
        }

        /// <summary>Promotes one rank, spending its Performance cost. Returns false if not possible.</summary>
        public static bool Promote(Pawn pawn)
        {
            if (!CanBePromoted(pawn))
                return false;
            RoyalTitleDef next = NextPromotion(pawn);
            bool changed = false;
            Guarded(() => changed = pawn.royalty.TryUpdateTitle(PMCFaction.Faction, sendLetter: true, updateTo: next));
            return changed;
        }

        /// <summary>
        /// Whether this presider may promote this candidate one rank: anyone with command authority (an officer, or
        /// the acting commander) promotes soldiers; an officer is promoted only by another officer at or above the target rank.
        /// </summary>
        public static bool CanPresideOver(Pawn presider, Pawn candidate)
        {
            if (presider == null || presider == candidate)
                return false;
            RoyalTitleDef target = NextPromotion(candidate);
            if (target == null)
                return false;
            if (Membership.IsSoldier(candidate))
                return Membership.IsOfficer(presider) || CommandState.IsActingCommander(presider);
            return Membership.IsOfficer(presider) && Membership.RankOf(presider).seniority >= target.seniority;
        }

        /// <summary>Whether any officer of the unit, other than the candidate, could preside over their next promotion.</summary>
        public static bool AnyLocalPresiderFor(Pawn candidate)
        {
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (Membership.CountsTowardCapacity(pawns[i]) && CanPresideOver(pawns[i], candidate))
                    return true;
            }
            return false;
        }

        /// <summary>Performance a commission costs: that of the first officer rank.</summary>
        public static int CommissionCost => PMC_DefOf.PMC_SecondLieutenant.favorCost;

        /// <summary>Whether a soldier meets the bar for a commission: senior NCO rank, Intellectual and Social, and the Performance.</summary>
        public static AcceptanceReport CanBeCommissioned(Pawn pawn)
        {
            CommandDef tuning = PMC_DefOf.PMC_Command;
            if (!Membership.IsSoldier(pawn))
                return "PMC_CannotCommission_NotSoldier".Translate(pawn.Named("PAWN"));
            if (Membership.RankOf(pawn).seniority < tuning.commissionMinRank.seniority)
                return "PMC_CannotCommission_Rank".Translate(pawn.Named("PAWN"), tuning.commissionMinRank.GetLabelCapFor(pawn).Named("RANK"));
            int intellectual = pawn.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0;
            int social = pawn.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0;
            if (intellectual < tuning.commissionMinIntellectual || social < tuning.commissionMinSocial)
                return "PMC_CannotCommission_Skills".Translate(pawn.Named("PAWN"), tuning.commissionMinIntellectual.Named("INT"), tuning.commissionMinSocial.Named("SOC"));
            if (pawn.royalty.GetFavor(PMCFaction.Faction) < CommissionCost)
                return "PMC_CannotCommission_Performance".Translate(pawn.Named("PAWN"), CommissionCost.Named("COST"));
            return true;
        }

        /// <summary>Commissions a soldier as a second lieutenant, spending the cost. No payout for the skipped ranks.</summary>
        public static bool Commission(Pawn pawn)
        {
            if (!CanBeCommissioned(pawn).Accepted)
                return false;
            Faction pmc = PMCFaction.Faction;
            int left = pawn.royalty.GetFavor(pmc) - CommissionCost;
            SetRank(pawn, PMC_DefOf.PMC_SecondLieutenant);
            pawn.royalty.SetFavor(pmc, left, notifyOnFavorChanged: false);
            PMCMod.Debug($"commissioned {pawn} ({left} Performance left)");
            return true;
        }

        /// <summary>Quietly removes the rank, keeping rank and Performance for a later re-enlistment.</summary>
        public static void DischargeHonorable(Pawn pawn)
        {
            Faction pmc = PMCFaction.Faction;
            RoyalTitleDef rank = Membership.RankOf(pawn);
            if (rank == null)
                return;
            int performance = pawn.royalty.GetFavor(pmc);
            PMCGameComponent.Instance?.StoreDischargeRecord(pawn, new DischargeRecord(rank, performance));
            Guarded(() => pawn.royalty.SetTitle(pmc, null, grantRewards: false, rewardsOnlyForNewestTitle: false, sendLetter: false));
            PMCMod.Debug($"honorable discharge: {pawn} ({rank.defName}, {performance} Performance)");
        }

        /// <summary>Removes the rank and wipes both rank and Performance.</summary>
        public static void DischargeDishonorable(Pawn pawn)
        {
            Faction pmc = PMCFaction.Faction;
            PMCGameComponent.Instance?.TakeDischargeRecord(pawn);
            if (Membership.RankOf(pawn) == null)
                return;
            Guarded(() => pawn.royalty.SetTitle(pmc, null, grantRewards: false, rewardsOnlyForNewestTitle: false, sendLetter: false));
            PMCMod.Debug($"dishonorable discharge: {pawn}");
        }
    }
}
