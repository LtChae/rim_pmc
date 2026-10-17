using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>An active plan, backed by the officer who drafted it.</summary>
    public class Plan : IExposable
    {
        public PlanDef def;
        public Pawn backer;

        /// <summary>0.4..1, from the backer's Intellectual and Social when the plan was finished.</summary>
        public float quality;
        public int startTick;
        public int endTick;
        public int lastReviewTick;

        /// <summary>The contract an operation order is bound to; null for other plans.</summary>
        public Quest quest;

        // The contract's maps, refreshed at plan upkeep (not saved).
        private HashSet<MapParent> contractMaps;

        public HashSet<MapParent> ContractMaps => contractMaps ?? (contractMaps = OperationOrder.ContractMaps(quest));

        public void RefreshContractMaps() => contractMaps = null;

        public int ReviewDueTick => lastReviewTick + def.ReviewIntervalTicks;

        public float DaysOverdue => Mathf.Max(0f, (Find.TickManager.TicksGame - ReviewDueTick) / (float)GenDate.TicksPerDay);

        /// <summary>1 while reviewed on time, falling per day overdue.</summary>
        public float Freshness => Mathf.Clamp01(1f - DaysOverdue * def.decayPerDayOverdue);

        /// <summary>Quality, weakened by missed reviews and by an understrength command.</summary>
        public float Strength => quality * Freshness * CommandState.PlanFactor;

        public bool Expired => Find.TickManager.TicksGame >= endTick;

        /// <summary>Review is offered from a day before it is due.</summary>
        public bool ReviewWanted => Find.TickManager.TicksGame >= ReviewDueTick - GenDate.TicksPerDay;

        /// <summary>Quality from the average of Intellectual and Social: 0 skill = 0.4, 20 = 1.0.</summary>
        public static float QualityFor(Pawn officer)
        {
            if (officer?.skills == null)
                return 0.4f;
            float avg = (officer.skills.GetSkill(SkillDefOf.Intellectual).Level + officer.skills.GetSkill(SkillDefOf.Social).Level) / 2f;
            return Mathf.Lerp(0.4f, 1f, avg / SkillRecord.MaxLevel);
        }

        public void ExposeData()
        {
            Scribe_Defs.Look(ref def, "def");
            Scribe_References.Look(ref backer, "backer");
            Scribe_Values.Look(ref quality, "quality");
            Scribe_Values.Look(ref startTick, "startTick");
            Scribe_Values.Look(ref endTick, "endTick");
            Scribe_Values.Look(ref lastReviewTick, "lastReviewTick");
            Scribe_References.Look(ref quest, "quest");
        }
    }
}
