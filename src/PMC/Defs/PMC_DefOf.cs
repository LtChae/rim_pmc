using RimWorld;
using Verse;

namespace PMC
{
    [DefOf]
    public static class PMC_DefOf
    {
        public static FactionDef PMC_Company;

        public static RoyalTitleDef PMC_Private;
        public static RoyalTitleDef PMC_SergeantMajor;
        public static RoyalTitleDef PMC_SecondLieutenant;
        public static RoyalTitleDef PMC_Colonel;

        public static ContractPoolDef PMC_Contracts;

        public static ThingDef PMC_Ration;
        public static ThingDef PMC_Flagpole;
        public static ThingDef PMC_SupplyBeacon;

        public static SupplyEntitlementDef PMC_StandardEntitlement;

        public static SpecialThingFilterDef PMC_AllowIssued;

        public static ThoughtDef PMC_ProudToServe;
        public static ThoughtDef PMC_SignedThePapers;
        public static ThoughtDef PMC_Promoted;
        public static ThoughtDef PMC_PromotedProud;

        static PMC_DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(PMC_DefOf));
    }
}
