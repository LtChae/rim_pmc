using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PMC
{
    /// <summary>
    /// Sends members to drill: always in Drill hours (like Meditate hours, even with a full meter: skills still
    /// train), and in free hours while below target. Prefers buildings that train a skill (ranges, dummies); the
    /// flagpole formation is the fallback.
    /// Sits in the Humanlike think tree's needs sorter next to Meditate (see Patches/PMC_ThinkTree.xml).
    /// </summary>
    public class JobGiver_Drill : ThinkNode_JobGiver
    {
        public const float DrillHourPriority = 9f;
        public const float FreeTimePriority = 6.5f;
        public const float FullLevel = 0.99f;

        /// <summary>Score bonus for a building that trains a skill: beats any formation within reach.</summary>
        public const float SkillBuildingBonus = 3f;

        private static readonly List<Building> tmpCandidates = new List<Building>();

        public override float GetPriority(Pawn pawn)
        {
            Need_Drill need = DrillRules.NeedOf(pawn);
            if (need == null || pawn.Downed || !pawn.Spawned)
                return 0f;
            if (DrillRules.InDrillHour(pawn))
                return DrillHourPriority;
            TimeAssignmentDef assignment = pawn.timetable?.CurrentAssignment ?? TimeAssignmentDefOf.Anything;
            if (assignment == TimeAssignmentDefOf.Anything && need.WantsFreeTimeDrill)
                return FreeTimePriority;
            return 0f;
        }

        protected override Job TryGiveJob(Pawn pawn)
        {
            if (DrillRules.NeedOf(pawn) == null || pawn.Map == null)
                return null;
            return TryMakeDrillJob(pawn);
        }

        /// <summary>The best drill job available to this pawn right now, or null.</summary>
        public static Job TryMakeDrillJob(Pawn pawn)
        {
            Building best = null;
            IntVec3 bestCell = IntVec3.Invalid;
            float bestScore = float.MinValue;
            foreach (Building building in DrillBuildings(pawn.Map))
            {
                DrillActivityExtension ext = building.def.GetModExtension<DrillActivityExtension>();
                if (!CanUse(pawn, building, ext, out IntVec3 cell))
                    continue;
                float score = Score(pawn, building, ext, cell);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = building;
                    bestCell = cell;
                }
            }
            if (best == null)
                return null;
            Job job = JobMaker.MakeJob(PMC_DefOf.PMC_DrillJob, best, bestCell);
            return job;
        }

        public static List<Building> DrillBuildings(Map map)
        {
            tmpCandidates.Clear();
            foreach (Building building in map.listerBuildings.allBuildingsColonist)
            {
                if (building.def.HasModExtension<DrillActivityExtension>())
                    tmpCandidates.Add(building);
            }
            return tmpCandidates;
        }

        public static bool CanUse(Pawn pawn, Building building, DrillActivityExtension ext, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (ext == null || !building.Spawned || building.IsForbidden(pawn) || building.IsBurning())
                return false;
            if (building.TryGetComp<CompUnitColors>() is CompUnitColors colors && !colors.CanUseNow.Accepted)
                return false;
            if (ext.requiresViolence && pawn.WorkTagIsDisabled(WorkTags.Violent))
                return false;
            if (ext.requiresRangedWeapon && pawn.equipment?.Primary?.def.IsRangedWeapon != true)
                return false;
            if (ext.skill != null && pawn.skills?.GetSkill(ext.skill)?.TotallyDisabled == true)
                return false;

            if (!ext.Formation)
            {
                if (!building.def.hasInteractionCell || !pawn.CanReserve(building) ||
                    !pawn.CanReserveAndReach(building.InteractionCell, PathEndMode.OnCell, Danger.Some))
                    return false;
                cell = building.InteractionCell;
                return true;
            }

            if (FormationUsers(building) >= ext.formationSlots)
                return false;
            return TryFindFormationCell(pawn, building, ext, out cell);
        }

        /// <summary>Members currently drilling at this building.</summary>
        public static int FormationUsers(Building building)
        {
            int count = 0;
            IReadOnlyList<Pawn> pawns = building.Map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Job job = pawns[i].CurJob;
                if (job != null && job.def == PMC_DefOf.PMC_DrillJob && job.targetA.Thing == building)
                    count++;
            }
            return count;
        }

        private static bool TryFindFormationCell(Pawn pawn, Building building, DrillActivityExtension ext, out IntVec3 cell)
        {
            Map map = building.Map;
            CellRect footprint = building.OccupiedRect();
            int cells = GenRadial.NumCellsInRadius(ext.formationRadius);
            for (int i = 0; i < cells; i++)
            {
                IntVec3 c = building.Position + GenRadial.RadialPattern[i];
                if (!c.InBounds(map) || footprint.Contains(c) || footprint.ExpandedBy(1).Contains(c))
                    continue;
                if (!c.Standable(map) || c.GetFirstBuilding(map) != null || c.GetRoom(map) != building.GetRoom())
                    continue;
                if (pawn.CanReserveAndReach(c, PathEndMode.OnCell, Danger.Some))
                {
                    cell = c;
                    return true;
                }
            }
            cell = IntVec3.Invalid;
            return false;
        }

        private static float Score(Pawn pawn, Building building, DrillActivityExtension ext, IntVec3 cell)
        {
            float score = ext.drillPerHour * 10f;
            if (ext.skill != null)
                score += SkillBuildingBonus;
            if (ext.skill != null && pawn.skills != null)
                score += Mathf.Max(0f, 10 - pawn.skills.GetSkill(ext.skill).Level) * 0.05f;
            score -= pawn.Position.DistanceTo(cell) * 0.01f;
            return score + Rand.Range(0f, 0.3f);
        }
    }
}
