using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Marks a building as a drill activity. Single-user activities are used from the interaction cell;
    /// formation activities (formationSlots > 0) take up to that many members on cells around the building.
    /// </summary>
    public class DrillActivityExtension : DefModExtension
    {
        /// <summary>Drill gained per in-game hour of activity, before unit modifiers.</summary>
        public float drillPerHour = 0.07f;

        public SkillDef skill;
        public float xpPerTick;

        public bool requiresRangedWeapon;
        public bool requiresViolence = true;

        /// <summary>Extra rest lost per hour (hard physical training).</summary>
        public float restFallPerHour;

        /// <summary>0 = one user at the interaction cell; otherwise how many members can form up around it.</summary>
        public int formationSlots;
        public float formationRadius = 4f;

        public bool Formation => formationSlots > 0;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (drillPerHour <= 0f)
                yield return "drillPerHour must be positive";
            if (skill != null && xpPerTick <= 0f)
                yield return "skill set but xpPerTick is not positive";
        }
    }
}
