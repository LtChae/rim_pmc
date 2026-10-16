using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Policies follow status. Followers get variants of the default food and apparel policies that exclude
    /// rations and issued kit; members get the defaults. A pawn is only moved between our pair of policies,
    /// so a policy the player picked by hand is left alone.
    /// </summary>
    public static class PolicyManager
    {
        public static void Apply(Pawn pawn)
        {
            PMCGameComponent comp = PMCGameComponent.Instance;
            if (comp == null || pawn == null || pawn.Dead || pawn.Faction == null || !pawn.Faction.IsPlayer)
                return;
            bool member = Membership.IsMember(pawn);

            if (pawn.foodRestriction != null && pawn.foodRestriction.Configurable)
            {
                FoodPolicy memberPolicy = Current.Game.foodRestrictionDatabase.DefaultFoodRestriction();
                FoodPolicy followerPolicy = comp.FollowerFoodPolicy();
                FoodPolicy current = pawn.foodRestriction.CurrentFoodPolicy;
                if (member && current == followerPolicy)
                    pawn.foodRestriction.CurrentFoodPolicy = memberPolicy;
                else if (!member && current == memberPolicy)
                    pawn.foodRestriction.CurrentFoodPolicy = followerPolicy;
            }

            if (pawn.outfits != null)
            {
                ApparelPolicy memberPolicy = Current.Game.outfitDatabase.DefaultOutfit();
                ApparelPolicy followerPolicy = comp.FollowerApparelPolicy();
                ApparelPolicy current = pawn.outfits.CurrentApparelPolicy;
                if (member && current == followerPolicy)
                    pawn.outfits.CurrentApparelPolicy = memberPolicy;
                else if (!member && current == memberPolicy)
                    pawn.outfits.CurrentApparelPolicy = followerPolicy;
            }
        }

        public static FoodPolicy MakeFollowerFoodPolicy()
        {
            FoodRestrictionDatabase db = Current.Game.foodRestrictionDatabase;
            FoodPolicy policy = db.MakeNewFoodRestriction();
            policy.CopyFrom(db.DefaultFoodRestriction());
            policy.label = "PMC_FollowerFoodPolicy".Translate();
            policy.filter.SetAllow(PMC_DefOf.PMC_Ration, false);
            return policy;
        }

        public static ApparelPolicy MakeFollowerApparelPolicy()
        {
            OutfitDatabase db = Current.Game.outfitDatabase;
            ApparelPolicy policy = db.MakeNewOutfit();
            policy.CopyFrom(db.DefaultOutfit());
            policy.label = "PMC_FollowerApparelPolicy".Translate();
            policy.filter.SetAllow(PMC_DefOf.PMC_AllowIssued, false);
            return policy;
        }
    }
}
