using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// A type of staff plan the unit can draft in the Unit tab, at one of three tiers. Its effect is a hediff on unit
    /// members (one stage per tier), plus optional unit-wide modifiers given per tier in <see cref="tiers"/>.
    /// </summary>
    public class PlanDef : Def
    {
        public HediffDef hediff;

        /// <summary>Multipliers on the unit-size upkeep and draft cost (CommandDef), so a strong plan can cost more.</summary>
        public float upkeepFactor = 1f;
        public float draftFactor = 1f;

        /// <summary>
        /// How much the unit's size adds to the cost (1 = fully, 0 = not at all). Plans whose value doesn't grow with
        /// the unit (one intelligence estimate serves any size) use 0.
        /// </summary>
        public float unitSizeScaling = 1f;

        /// <summary>Readiness buffer in days of upkeep; 0 uses CommandDef.planBufferDays.</summary>
        public float bufferDays;

        /// <summary>Only members on a player home map benefit.</summary>
        public bool homeMapOnly;

        /// <summary>An operation order: drafted for one company contract, effective only on its maps, ends with it.</summary>
        public bool boundToContract;

        /// <summary>Unit-wide effects at Basic, Solid and Comprehensive (exactly three; empty entries for none).</summary>
        public List<PlanTierEffects> tiers;

        public PlanTierEffects EffectsAt(PlanTier tier) => tiers[(int)tier];

        public float BufferDays => bufferDays > 0f ? bufferDays : PMC_DefOf.PMC_Command.planBufferDays;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (hediff == null)
                yield return "no hediff";
            else if (hediff.stages == null || hediff.stages.Count != PlanTierUtility.Count)
                yield return "hediff needs one stage per tier";
            if (upkeepFactor <= 0f || draftFactor <= 0f)
                yield return "upkeepFactor and draftFactor must be positive";
            if (tiers == null || tiers.Count != PlanTierUtility.Count)
            {
                yield return "tiers needs exactly " + PlanTierUtility.Count + " entries (Basic, Solid, Comprehensive)";
                yield break;
            }
            foreach (PlanTierEffects t in tiers)
            {
                if (t.supplyFactors != null && t.supplyFactors.Any(f => f.thing == null))
                    yield return "supplyFactors entry with no thing";
                if (t.supplyExtras != null && t.supplyExtras.Any(e => e.thing == null))
                    yield return "supplyExtras entry with no thing";
            }
        }
    }

    /// <summary>A plan's unit-wide modifiers at one tier (1 = none for factors, 0 for offsets).</summary>
    public class PlanTierEffects
    {
        public float drillGainFactor = 1f;
        public float drillDrainFactor = 1f;
        public float supplyIntervalFactor = 1f;

        /// <summary>Scales the gap between the standing supply factor and full supply (0.5 halves the loss).</summary>
        public float standingShortfallFactor = 1f;

        public float badIntelChanceFactor = 1f;
        public float fobWarningDaysOffset;

        /// <summary>Scales the chance that an enemy fighter drops Intel (campaigns).</summary>
        public float intelDropFactor = 1f;
        public float recruitIntervalFactor = 1f;
        public int recruitMaxSkillOffset;

        /// <summary>Recreation gain of members (Need_Joy.GainJoy prefix).</summary>
        public float joyGainFactor = 1f;

        /// <summary>
        /// What the plan changes in HQ's supply drops: multipliers on entitlement lines and extra lines. CE ammo
        /// follows any gun added or scaled.
        /// </summary>
        public List<SupplyFactor> supplyFactors;
        public List<SupplyEntry> supplyExtras;

        public bool ChangesSupply => !supplyFactors.NullOrEmpty() || !supplyExtras.NullOrEmpty();
    }
}
