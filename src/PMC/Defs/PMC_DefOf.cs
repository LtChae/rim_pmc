using RimWorld;
using Verse;

namespace PMC
{
    [DefOf]
    public static class PMC_DefOf
    {
        public static FactionDef PMC_Company;

        public static RoyalTitleDef PMC_Private;
        public static RoyalTitleDef PMC_Corporal;
        public static RoyalTitleDef PMC_Sergeant;
        public static RoyalTitleDef PMC_SergeantMajor;
        public static RoyalTitleDef PMC_SecondLieutenant;
        public static RoyalTitleDef PMC_Lieutenant;
        public static RoyalTitleDef PMC_Captain;
        public static RoyalTitleDef PMC_Major;
        public static RoyalTitleDef PMC_Colonel;

        public static PreceptDef PMC_Enlistment;

        public static ContractPoolDef PMC_Contracts;
        public static SitePartDef PMC_HoldPositionSite;
        public static SitePartDef PMC_PatrolWaypoint;
        public static QuestScriptDef PMC_Patrol;
        public static QuestScriptDef PMC_Deployment;
        public static QuestScriptDef PMC_DefendFOB;
        public static QuestScriptDef PMC_HoldPosition;
        public static QuestScriptDef PMC_Redeployment;
        public static WorldObjectDef PMC_AssemblyArea;
        public static WorldObjectDef PMC_PatrolCheckpoint;
        public static ShipJobDef PMC_RedeployWait;
        public static LetterDef PMC_RedeployTransportChoice;

        public static CampaignDef PMC_Campaign;
        public static WorldObjectDef PMC_EnemyFOB;
        public static SitePartDef PMC_ObservationPostSite;
        public static SitePartDef PMC_EnemyDepot;
        public static SitePartDef PMC_EnemyOutpost;
        public static SitePartDef PMC_ConvoySite;
        public static SitePartDef PMC_EnemyFOBSite;
        public static ThingDef PMC_EnemySupplyCache;
        public static ThingDef PMC_EnemyCommandPost;
        public static ShipJobDef PMC_RotationWait;

        public static RoyalTitlePermitDef PMC_EmergencySupplies;
        public static RoyalTitlePermitDef PMC_ReinforcementSquad;
        public static RoyalTitlePermitDef PMC_ReinforcementVeterans;
        public static RoyalTitlePermitDef PMC_FireMission;
        public static RoyalTitlePermitDef PMC_LightMortar;
        public static AbilityDef PMC_Charge;
        public static AbilityDef PMC_HoldTheLine;

        public static ThingDef PMC_Ration;
        public static ThingDef PMC_ProteinBase;
        public static ThingDef PMC_VegetableBase;
        public static ThingDef PMC_Scrip;
        public static ThingDef PMC_Intel;
        public static TraderKindDef PMC_Quartermaster;
        public static ThingDef PMC_Flagpole;
        public static ThingDef PMC_OperationsTable;
        public static ThingDef PMC_FiringRange;
        public static ThingDef PMC_SparringDummy;

        public static NeedDef PMC_DrillNeed;
        public static HediffDef PMC_Drilled;
        public static TimeAssignmentDef PMC_Drill;
        public static JobDef PMC_DrillJob;
        public static JobDef PMC_StaffWorkJob;
        public static JobDef PMC_AnalyzeIntelJob;
        public static WorkTypeDef PMC_StaffWork;
        public static StatDef PMC_PlanningSpeed;
        public static StatDef PMC_PlanningSpeedFactor;
        public static StatDef PMC_ShootingLearningFactor;
        public static StatDef PMC_MeleeLearningFactor;
        public static MainButtonDef PMC_Unit;

        public static PlanDef PMC_DefensivePosture;
        public static PlanDef PMC_Logistics;
        public static PlanDef PMC_TrainingPlan;
        public static PlanDef PMC_OperationOrder;
        public static PlanDef PMC_CasualtyCare;
        public static PlanDef PMC_Morale;
        public static PlanDef PMC_Intelligence;
        public static PlanDef PMC_Personnel;
        public static PlanDef PMC_FieldFortification;
        public static PlanDef PMC_StormUnit;

        public static SupplyEntitlementDef PMC_StandardEntitlement;
        public static IncidentDef PMC_SupplyDropLost;
        public static IncidentDef PMC_QuartermasterAway;

        public static CommandDef PMC_Command;
        public static HediffDef PMC_ActingCommander;
        public static ThoughtDef PMC_CommandUnderstrength;
        public static ThoughtDef PMC_InUniform;
        public static HediffDef PMC_Dispatched;
        public static QuestScriptDef PMC_ReplacementOfficer;
        public static QuestScriptDef PMC_Recruits;
        public static QuestScriptDef PMC_PromotionBoard;
        public static QuestScriptDef PMC_FoundingOfficer;
        public static QuestScriptDef PMC_ServiceOffer;
        public static PawnKindDef PMC_Veteran;
        public static PawnKindDef PMC_Officer;
        public static PawnKindDef PMC_Recruit;

        public static SpecialThingFilterDef PMC_AllowIssued;

        public static ThoughtDef PMC_ProudToServe;
        public static ThoughtDef PMC_SignedThePapers;
        public static ThoughtDef PMC_Promoted;
        public static ThoughtDef PMC_PromotedProud;
        public static ThoughtDef PMC_Commissioned;
        public static ThoughtDef PMC_CommissionedProud;
        public static ThoughtDef PMC_RationFatigue;
        public static ThoughtDef PMC_AteNutrientBase;

        static PMC_DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(PMC_DefOf));
    }
}
