using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PMC
{
    // Vanilla's work and rest priorities end in "throw NotImplementedException" for any timetable assignment they
    // don't know, so a new block must answer for itself. Joy is safe: it bails on allowJoy=false before the throw.

    /// <summary>In a Drill hour, work runs at the low priority Meditate hours use, so members drill first.</summary>
    [HarmonyPatch(typeof(JobGiver_Work), nameof(JobGiver_Work.GetPriority))]
    public static class Patch_JobGiver_Work_GetPriority
    {
        public static bool Prefix(Pawn pawn, ref float __result)
        {
            if (!DrillRules.InDrillHour(pawn))
                return true;
            __result = pawn.workSettings == null || !pawn.workSettings.EverWork ? 0f : 2f;
            return false;
        }
    }

    /// <summary>In a Drill hour, only an exhausted pawn goes to bed.</summary>
    [HarmonyPatch(typeof(JobGiver_GetRest), nameof(JobGiver_GetRest.GetPriority))]
    public static class Patch_JobGiver_GetRest_GetPriority
    {
        public const float ExhaustedBelow = 0.16f;

        public static bool Prefix(Pawn pawn, ref float __result)
        {
            if (!DrillRules.InDrillHour(pawn))
                return true;
            Need_Rest rest = pawn.needs?.rest;
            __result = rest != null && rest.CurLevel < ExhaustedBelow ? 8f : 0f;
            return false;
        }
    }

    /// <summary>
    /// The schedule tab's assignment picker is a fixed row of cells; this adds a Drill cell after the last one.
    /// Cells are half the picker rect wide, laid out left to right (5 vanilla cells with Royalty, which we require).
    /// </summary>
    [HarmonyPatch(typeof(TimeAssignmentSelector), nameof(TimeAssignmentSelector.DrawTimeAssignmentSelectorGrid))]
    public static class Patch_TimeAssignmentSelector_DrawGrid
    {
        public static void Postfix(Rect rect)
        {
            TimeAssignmentDef drill = PMC_DefOf.PMC_Drill;
            if (drill == null)
                return;
            int vanillaCells = ModsConfig.RoyaltyActive ? 5 : 4;
            rect.yMax -= 2f;
            float cellWidth = rect.width / 2f;
            var cell = new Rect(rect.x + cellWidth * vanillaCells, rect.y, cellWidth, rect.height / 2f).ContractedBy(2f);

            GUI.DrawTexture(cell, drill.ColorTexture);
            if (Widgets.ButtonInvisible(cell))
            {
                TimeAssignmentSelector.selectedAssignment = drill;
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
            if (Mouse.IsOver(cell))
                Widgets.DrawHighlight(cell);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(cell, drill.LabelCap);
            Text.Anchor = TextAnchor.UpperLeft;
            if (TimeAssignmentSelector.selectedAssignment == drill)
                Widgets.DrawBox(cell, 2);
        }
    }
}
