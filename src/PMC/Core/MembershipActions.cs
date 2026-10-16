using System;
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

        /// <summary>Directly sets a rank (scenario start, commissions). Pays out nothing for skipped ranks.</summary>
        public static void SetRank(Pawn pawn, RoyalTitleDef rank)
        {
            Faction pmc = PMCFaction.Faction;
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
