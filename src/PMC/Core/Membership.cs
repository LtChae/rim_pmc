using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The single membership lookup. Every system asks this, never "is a colonist".
    /// Status is derived from the pawn's PMC rank: no rank means camp follower.
    /// </summary>
    public static class Membership
    {
        public static RoyalTitleDef RankOf(Pawn pawn)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc == null || pawn?.royalty == null)
                return null;
            return pawn.royalty.GetCurrentTitle(pmc);
        }

        public static RankExtension RankInfo(RoyalTitleDef rank) => rank?.GetModExtension<RankExtension>();

        public static bool IsOfficerRank(RoyalTitleDef rank) => RankInfo(rank)?.track == RankTrack.Officer;

        public static bool IsEnlistedRank(RoyalTitleDef rank) => RankInfo(rank)?.track == RankTrack.Enlisted;

        /// <summary>Rank-derived status, regardless of which faction the pawn belongs to.</summary>
        public static MemberStatus RankStatus(Pawn pawn)
        {
            RankExtension info = RankInfo(RankOf(pawn));
            if (info == null)
                return MemberStatus.Follower;
            return info.track == RankTrack.Officer ? MemberStatus.Officer : MemberStatus.Soldier;
        }

        /// <summary>Status within the player's unit. Non-player pawns are never unit members.</summary>
        public static MemberStatus Status(Pawn pawn)
        {
            if (pawn?.Faction == null || !pawn.Faction.IsPlayer)
                return MemberStatus.Follower;
            return RankStatus(pawn);
        }

        public static bool IsMember(Pawn pawn) => Status(pawn) != MemberStatus.Follower;

        public static bool IsSoldier(Pawn pawn) => Status(pawn) == MemberStatus.Soldier;

        public static bool IsOfficer(Pawn pawn) => Status(pawn) == MemberStatus.Officer;

        public static bool IsFollower(Pawn pawn) => Status(pawn) == MemberStatus.Follower;

        /// <summary>Members count toward officer capacity except while held captive.</summary>
        public static bool CountsTowardCapacity(Pawn pawn)
        {
            if (!IsMember(pawn) || pawn.Dead)
                return false;
            return !pawn.IsPrisoner && !pawn.IsKidnapped();
        }

        /// <summary>Whether this pawn may be enlisted at all. Capacity is checked separately.</summary>
        public static AcceptanceReport CanEnlist(Pawn pawn)
        {
            if (pawn == null || pawn.Dead)
                return false;
            if (PMCFaction.Faction == null)
                return "PMC_CannotEnlist_NoCompany".Translate();
            if (pawn.royalty == null || !pawn.IsFreeNonSlaveColonist || pawn.IsQuestLodger())
                return "PMC_CannotEnlist_NotColonist".Translate(pawn.Named("PAWN"));
            if (pawn.IsMutant)
                return "PMC_CannotEnlist_Mutant".Translate(pawn.Named("PAWN"));
            if (!pawn.DevelopmentalStage.Adult())
                return "PMC_CannotEnlist_Child".Translate(pawn.Named("PAWN"));
            if (pawn.WorkTagIsDisabled(WorkTags.Violent))
                return "PMC_CannotEnlist_NonViolent".Translate(pawn.Named("PAWN"));
            if (IsMember(pawn))
                return "PMC_CannotEnlist_AlreadyMember".Translate(pawn.Named("PAWN"));
            return true;
        }
    }
}
