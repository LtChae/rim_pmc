using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Tuning for the chain of command: capacity, overstretch, standing, replacements and the promotion board.</summary>
    public class CommandDef : Def
    {
        // ---- capacity ----
        /// <summary>Officers with at least this Social skill provide extra command points.</summary>
        public int socialBonusThreshold = 12;
        public int socialBonusPoints = 1;

        /// <summary>Command points of an acting commander (the senior NCO while the unit has no officers).</summary>
        public int actingCommanderPoints = 2;

        /// <summary>Lowest enlisted rank that can stand in as acting commander.</summary>
        public RoyalTitleDef actingCommanderMinRank;

        // ---- overstretch ----
        public float overstretchGraceDays = 2f;
        public float understrengthDrillDrainFactor = 1.5f;
        /// <summary>Plan upkeep multiplier while the command is understrength.</summary>
        public float understrengthPlanUpkeepFactor = 1.33f;

        // ---- plans (staff hours) ----
        /// <summary>Draft cost and upkeep multipliers per plan tier (Basic, Solid, Comprehensive).</summary>
        public List<float> planTierDraftFactors = new List<float> { 1f, 2f, 3.5f };
        public List<float> planTierUpkeepFactors = new List<float> { 1f, 1.75f, 3f };

        /// <summary>Upkeep of an active plan, in staff hours a day: base + perMember x unit size.</summary>
        public float planUpkeepBase = 1f;
        public float planUpkeepPerMember = 0.2f;

        /// <summary>Staff hours to draft a plan: base + perMember x unit size, locked when the draft starts.</summary>
        public float planDraftBase = 6f;
        public float planDraftPerMember = 1.5f;

        /// <summary>A plan's readiness buffer, in days of upkeep (a PlanDef may set its own).</summary>
        public float planBufferDays = 3f;

        /// <summary>Staff work is offered while a plan's readiness is below this share of its buffer.</summary>
        public float staffWorkWantedBelow = 0.75f;

        /// <summary>A lapsed plan comes back into effect once refilled to this many days of readiness.</summary>
        public float planReturnDays = 1f;

        /// <summary>Plan slots an acting commander provides while no officer is on duty.</summary>
        public int actingCommanderPlanSlots = 1;

        // ---- standing (the company's goodwill with the player) ----
        /// <summary>Standing never drops below this, so the company stays an ally (vanilla breaks an alliance at 0).</summary>
        public int standingFloor = 1;

        /// <summary>Standing at or above this gets full supply; at 0 supply runs at minSupplyFactor.</summary>
        public int fullSupplyStanding = 75;
        public float minSupplyFactor = 0.5f;

        public int penaltyRefusedReplacement = 10;
        public int penaltyVisitorLost = 15;
        public int penaltyEscortLost = 5;

        /// <summary>A contract or campaign mission left to lapse. Well below the cost of accepting and failing one.</summary>
        public int penaltyIgnoredMission = 3;

        /// <summary>Losing the unit colors, and how soon HQ drops a replacement set.</summary>
        public int penaltyColorsLost = 10;
        public FloatRange colorsReplacementDays = new FloatRange(1f, 2f);

        // ---- replacements ----
        public FloatRange replacementOfficerWindowDays = new FloatRange(2f, 5f);

        /// <summary>While understrength with officers present, the chance per day that HQ offers another officer.</summary>
        public float understrengthOfficerChancePerDay = 0.1f;

        public FloatRange recruitIntervalDays = new FloatRange(10f, 15f);
        public int recruitMinStanding = 50;
        public int recruitMaxPerDelivery = 2;

        /// <summary>Recruits arrive with combat skills no higher than this.</summary>
        public int recruitMaxCombatSkill = 6;

        // ---- commissions ----
        public RoyalTitleDef commissionMinRank;
        public int commissionMinIntellectual = 6;
        public int commissionMinSocial = 6;

        // ---- promotion board ----
        public float boardWaitDays = 2f;
        public float boardCooldownDays = 10f;
        public FloatRange boardArrivalDelayDays = new FloatRange(0.5f, 1f);
        public int boardEscortCount = 3;

        // ---- service contract ----
        /// <summary>How long into an unsigned game HQ sends its one-off offer to sign on.</summary>
        public FloatRange contractOfferDays = new FloatRange(8f, 15f);

        /// <summary>When the offer can't be sent (the company is hostile, say), how long until HQ looks again.</summary>
        public float contractOfferRetryDays = 1f;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (actingCommanderMinRank == null)
                yield return "actingCommanderMinRank is not set";
            if (commissionMinRank == null)
                yield return "commissionMinRank is not set";
            if (standingFloor < 1)
                yield return "standingFloor below 1 would let the alliance break";
            if (planTierDraftFactors == null || planTierDraftFactors.Count != PlanTierUtility.Count
                || planTierUpkeepFactors == null || planTierUpkeepFactors.Count != PlanTierUtility.Count)
                yield return "planTierDraftFactors and planTierUpkeepFactors need one entry per plan tier";
        }
    }
}
