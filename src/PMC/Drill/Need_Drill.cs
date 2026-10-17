using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// One Drill meter per unit member. It drains faster the higher it is (in bands) and is topped up by drill
    /// activities. The player sets a target: below it, members drill in free time as well as in Drill hours.
    /// The level is mirrored onto the PMC_Drilled hediff, which carries the combat bonuses and the target slider.
    /// </summary>
    public class Need_Drill : Need
    {
        public const float DefaultTarget = 0.6f;

        /// <summary>Drain per day by band: below LowBand, below HighBand, and above.</summary>
        public const float LowBand = 0.3f;
        public const float HighBand = 0.7f;
        public const float LowDrainPerDay = 0.03f;
        public const float MidDrainPerDay = 0.06f;
        public const float HighDrainPerDay = 0.10f;

        private const int IntervalTicks = 150;

        private float target = DefaultTarget;

        public Need_Drill(Pawn pawn) : base(pawn)
        {
            threshPercents = new List<float> { target };
        }

        public float Target
        {
            get => target;
            set
            {
                target = Mathf.Clamp01(value);
                if (threshPercents == null)
                    threshPercents = new List<float>();
                threshPercents.Clear();
                threshPercents.Add(target);
            }
        }

        public bool BelowTarget => CurLevel < target - 0.005f;

        public override int GUIChangeArrow => IsFrozen ? 0 : (DrillRules.IsDrilling(pawn) ? 1 : -1);

        protected override bool IsFrozen => base.IsFrozen || pawn.Downed;

        public override void SetInitialLevel() => CurLevel = def?.baseLevel ?? 0.3f;

        public static float DrainPerDay(float level)
        {
            if (level < LowBand)
                return LowDrainPerDay;
            return level < HighBand ? MidDrainPerDay : HighDrainPerDay;
        }

        public override void NeedInterval()
        {
            if (!IsFrozen && !DrillRules.IsDrilling(pawn))
                CurLevel -= DrainPerDay(CurLevel) * DrillRules.DrainFactor(pawn) * IntervalTicks / GenDate.TicksPerDay;
            SyncHediff();
        }

        /// <summary>Raises Drill by a raw amount, scaled by the unit's gain modifiers (e.g. a Training plan).</summary>
        public void Gain(float amount)
        {
            CurLevel += amount * DrillRules.GainFactor(pawn);
        }

        /// <summary>Keeps the bonus hediff present and its severity equal to the level.</summary>
        public void SyncHediff()
        {
            if (pawn.health == null || pawn.Dead)
                return;
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_Drilled);
            if (hediff == null)
            {
                hediff = HediffMaker.MakeHediff(PMC_DefOf.PMC_Drilled, pawn);
                hediff.Severity = Mathf.Max(CurLevel, 0.001f);
                pawn.health.AddHediff(hediff);
                return;
            }
            float severity = Mathf.Max(CurLevel, 0.001f);
            if (!Mathf.Approximately(hediff.Severity, severity))
                hediff.Severity = severity;
        }

        public override void OnNeedRemoved()
        {
            Hediff hediff = pawn.health?.hediffSet.GetFirstHediffOfDef(PMC_DefOf.PMC_Drilled);
            if (hediff != null)
                pawn.health.RemoveHediff(hediff);
        }

        public override string GetTipString()
        {
            return base.GetTipString() + "\n\n" + "PMC_DrillNeedTip".Translate(target.ToStringPercent("0").Named("TARGET"),
                LowDrainPerDay.ToStringPercent("0.#").Named("LOW"), MidDrainPerDay.ToStringPercent("0.#").Named("MID"),
                HighDrainPerDay.ToStringPercent("0.#").Named("HIGH")).Resolve();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref target, "target", DefaultTarget);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                Target = target;
        }
    }
}
