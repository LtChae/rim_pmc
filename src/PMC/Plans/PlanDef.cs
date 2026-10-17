using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// A type of staff plan an officer can draft at the operations table. Its effect is a hediff on unit members
    /// (severity = plan strength), plus optional unit-wide modifiers scaled by strength.
    /// </summary>
    public class PlanDef : Def
    {
        public HediffDef hediff;

        /// <summary>Staff work needed to draft the plan (work units; a skilled officer does ~1 per tick).</summary>
        public float workAmount = 6000f;

        public float durationDays = 10f;

        /// <summary>The backer must review the plan this often or it starts to decay.</summary>
        public float reviewIntervalDays = 3f;
        public float reviewWork = 1500f;
        public float decayPerDayOverdue = 0.35f;

        /// <summary>Only members on a player home map benefit.</summary>
        public bool homeMapOnly;

        /// <summary>An operation order: drafted for one company contract, effective only on its maps, ends with it.</summary>
        public bool boundToContract;

        // Unit-wide modifiers at full strength (1 = none).
        public float drillGainFactor = 1f;
        public float drillDrainFactor = 1f;
        public float supplyIntervalFactor = 1f;

        public int ReviewIntervalTicks => (int)(reviewIntervalDays * GenDate.TicksPerDay);

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (hediff == null)
                yield return "no hediff";
            if (workAmount <= 0f || reviewWork <= 0f)
                yield return "workAmount and reviewWork must be positive";
        }
    }
}
