using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Drill lookups and the unit-wide modifiers that scale Drill gain and drain.</summary>
    public static class DrillRules
    {
        public static Need_Drill NeedOf(Pawn pawn) => pawn?.needs?.TryGetNeed<Need_Drill>();

        /// <summary>Drill level 0..1, or 0 for pawns without the need.</summary>
        public static float Level(Pawn pawn) => NeedOf(pawn)?.CurLevel ?? 0f;

        public static bool IsDrilling(Pawn pawn) => pawn?.CurJobDef == PMC_DefOf.PMC_DrillJob;

        public static bool InDrillHour(Pawn pawn) => pawn?.timetable?.CurrentAssignment == PMC_DefOf.PMC_Drill;

        /// <summary>Multiplier on Drill gained from activities.</summary>
        public static float GainFactor(Pawn pawn)
        {
            float factor = 1f;
            PlanManager.ApplyDrillGain(ref factor);
            return factor;
        }

        /// <summary>Multiplier on Drill drain: plans slow it, an understrength command speeds it up.</summary>
        public static float DrainFactor(Pawn pawn)
        {
            float factor = CommandState.DrillDrainFactor;
            PlanManager.ApplyDrillDrain(ref factor);
            return factor;
        }

        /// <summary>Sets a member's Drill directly (enlistment seed, scenario start, debug).</summary>
        public static void SetLevel(Pawn pawn, float level)
        {
            Need_Drill need = NeedOf(pawn);
            if (need == null)
                return;
            need.CurLevel = level;
            need.SyncHediff();
        }
    }
}
