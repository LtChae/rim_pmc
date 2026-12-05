using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// One Drill meter per unit member. It drains faster the higher it is (in bands) and is topped up by drill
    /// activities. The player sets a target: below it, members drill in free time as well as in Drill hours.
    /// Keeping it high is meant to cost real hours away from colony work: roughly 1.5 h a day at a range to hold
    /// "sharp", 3 h to hold "razor-sharp".
    /// The level is mirrored onto the PMC_Drilled hediff, which carries the combat bonuses and the target slider.
    /// </summary>
    public class Need_Drill : Need
    {
        /// <summary>The target a new member starts with: enough to hold "drilled" without costing much colony time.</summary>
        public const float DefaultTarget = 0.25f;

        /// <summary>
        /// The target saves omit when it equals this. Older saves wrote nothing for members left at the old
        /// default (60%), so this stays 0.6 to keep their targets; it is not the starting target.
        /// </summary>
        private const float SaveDefaultTarget = 0.6f;

        /// <summary>Drain per day by band: below LowBand, below HighBand, and above.</summary>
        public const float LowBand = 0.3f;
        public const float HighBand = 0.7f;
        public const float LowDrainPerDay = 0.05f;
        public const float MidDrainPerDay = 0.12f;
        public const float HighDrainPerDay = 0.20f;

        private const int IntervalTicks = 150;

        /// <summary>After drilling, the level holds this long before it starts to fade.</summary>
        public const int GraceTicks = GenDate.TicksPerHour * 6;

        private const int NeverDrilled = -GraceTicks - 1;

        private float target = DefaultTarget;
        private int lastDrillTick = NeverDrilled;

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

        /// <summary>How far below target the meter must fall before free-time drilling starts again.</summary>
        public const float ResumeMargin = 0.05f;

        /// <summary>Where a free-time session stops: the target, but never above what the meter can reach.</summary>
        public float StopLevel => Mathf.Min(target, JobGiver_Drill.FullLevel);

        public bool ReachedTarget => CurLevel >= StopLevel - 0.005f;

        /// <summary>
        /// Whether to start a free-time session. Lags the stop point by ResumeMargin, so a member who just finished
        /// doesn't start again (at another building) the moment the meter ticks down.
        /// </summary>
        public bool WantsFreeTimeDrill => CurLevel < StopLevel - ResumeMargin;

        /// <summary>Ticks left before Drill starts to fade (0 once it is fading).</summary>
        public int GraceTicksLeft => Mathf.Max(0, lastDrillTick + GraceTicks - Find.TickManager.TicksGame);

        public bool InGrace => GraceTicksLeft > 0;

        /// <summary>Restarts the grace period, as if the member had just drilled (tests, debug).</summary>
        public void ResetGrace(bool inGrace) => lastDrillTick = inGrace ? Find.TickManager.TicksGame : NeverDrilled;

        public override int GUIChangeArrow => DrillRules.IsDrilling(pawn) ? 1 : (IsFrozen || InGrace ? 0 : -1);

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
            if (!IsFrozen && !InGrace && !DrillRules.IsDrilling(pawn))
                CurLevel -= DrainPerDay(CurLevel) * DrillRules.DrainFactor(pawn) * IntervalTicks / GenDate.TicksPerDay;
            SyncHediff();
        }

        /// <summary>Raises Drill by a raw amount, scaled by the unit's gain modifiers (e.g. a Training plan).</summary>
        public void Gain(float amount)
        {
            CurLevel += amount * DrillRules.GainFactor(pawn);
            lastDrillTick = Find.TickManager.TicksGame;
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
            string tip = base.GetTipString() + "\n\n" + "PMC_DrillNeedTip".Translate(target.ToStringPercent("0").Named("TARGET"),
                LowDrainPerDay.ToStringPercent("0.#").Named("LOW"), MidDrainPerDay.ToStringPercent("0.#").Named("MID"),
                HighDrainPerDay.ToStringPercent("0.#").Named("HIGH"), GraceTicks.ToStringTicksToPeriod().Named("GRACE")).Resolve();
            if (InGrace)
                tip += "\n\n" + "PMC_DrillGraceTip".Translate(GraceTicksLeft.ToStringTicksToPeriod().Named("LEFT")).Resolve();
            return tip;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref target, "target", SaveDefaultTarget);
            Scribe_Values.Look(ref lastDrillTick, "lastDrillTick", NeverDrilled);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                Target = target;
        }
    }
}
