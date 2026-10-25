using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>How much staff work a plan gets: each tier costs more to draft and keep up, and does more.</summary>
    public enum PlanTier
    {
        Basic = 0,
        Solid = 1,
        Comprehensive = 2
    }

    public static class PlanTierUtility
    {
        public const int Count = 3;

        public static string Label(this PlanTier tier) => ("PMC_PlanTier_" + tier).Translate();

        public static string LabelCap(this PlanTier tier) => tier.Label().CapitalizeFirst();

        /// <summary>The effect hediff's severity for this tier (stages at 0, 0.5 and 0.9).</summary>
        public static float Severity(this PlanTier tier) => tier == PlanTier.Comprehensive ? 1f : tier == PlanTier.Solid ? 0.67f : 0.34f;

        public static IEnumerable<PlanTier> All()
        {
            yield return PlanTier.Basic;
            yield return PlanTier.Solid;
            yield return PlanTier.Comprehensive;
        }
    }

    /// <summary>
    /// An active plan. It belongs to the unit: staff hours keep its readiness topped up, and readiness drains at
    /// the plan's upkeep rate. At 0 the plan lapses (no effect) until it is refilled to the return threshold.
    /// </summary>
    public class Plan : IExposable
    {
        public PlanDef def;

        public PlanTier tier;

        /// <summary>Days of upkeep left in the buffer (0..def.BufferDays).</summary>
        public float readinessDays;

        /// <summary>Whether the effect applies. Off at 0 readiness, back on at CommandDef.planReturnDays.</summary>
        public bool inEffect = true;

        /// <summary>The contract an operation order is bound to; null for other plans.</summary>
        public Quest quest;

        // The contract's maps, refreshed at plan upkeep (not saved).
        private HashSet<MapParent> contractMaps;

        public HashSet<MapParent> ContractMaps => contractMaps ?? (contractMaps = OperationOrder.ContractMaps(quest));

        public void RefreshContractMaps() => contractMaps = null;

        public float ReadinessPercent => Mathf.Clamp01(readinessDays / def.BufferDays);

        /// <summary>The unit-wide effects of this plan's tier.</summary>
        public PlanTierEffects Effects => def.EffectsAt(tier);

        public string Label => PlanLabel(def, quest);

        /// <summary>The plan's label, with its contract for an operation order.</summary>
        public static string PlanLabel(PlanDef def, Quest quest) =>
            def.boundToContract && quest != null ? def.LabelCap + " (" + quest.name + ")" : def.LabelCap.ToString();

        public bool Matches(PlanDef d, Quest q) => def == d && (!d.boundToContract || quest == q);

        public void ExposeData()
        {
            Scribe_Defs.Look(ref def, "def");
            Scribe_Values.Look(ref tier, "tier");
            Scribe_Values.Look(ref readinessDays, "readinessDays");
            Scribe_Values.Look(ref inEffect, "inEffect", true);
            Scribe_References.Look(ref quest, "quest");
        }
    }

    /// <summary>
    /// The plan being drafted: staff hours toward a cost locked at the unit size when drafting started. An upgrade
    /// draft raises an existing plan (found by def and contract) from fromTier to tier, and costs the difference.
    /// </summary>
    public class PlanDraft : IExposable
    {
        public PlanDef def;
        public Quest quest;
        public PlanTier tier;
        public bool upgrade;
        public PlanTier fromTier;
        public float progress;
        public float cost;

        public float ProgressPercent => cost <= 0f ? 0f : Mathf.Clamp01(progress / cost);

        public string Label => Plan.PlanLabel(def, quest) + " (" + (upgrade
            ? "PMC_PlanUpgradeLabel".Translate(fromTier.Label().Named("FROM"), tier.Label().Named("TO")).Resolve()
            : tier.Label()) + ")";

        public bool Matches(PlanDef d, Quest q) => def == d && (!d.boundToContract || quest == q);

        public bool Matches(PlanDef d, PlanTier t, Quest q) => Matches(d, q) && tier == t;

        public void ExposeData()
        {
            Scribe_Defs.Look(ref def, "def");
            Scribe_References.Look(ref quest, "quest");
            Scribe_Values.Look(ref tier, "tier");
            Scribe_Values.Look(ref upgrade, "upgrade");
            Scribe_Values.Look(ref fromTier, "fromTier");
            Scribe_Values.Look(ref progress, "progress");
            Scribe_Values.Look(ref cost, "cost");
        }
    }
}
