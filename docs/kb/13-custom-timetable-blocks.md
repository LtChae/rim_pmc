# Custom timetable blocks (1.6)

How to add a schedule-tab assignment like Royalty's Meditate. Verified against the 1.6.4871 decompile.

## What the game does with assignments

- `TimeAssignmentDef` has `color`, `allowRest` and `allowJoy`. Pawns keep 24 of them in `Pawn_TimetableTracker.times`.
- Most systems only read the flags (`ThinkNode_Priority_Learn`, `JoyUtility`, `GatheringsUtility`, `RestUtility`), so they are safe with a new def.
- **Two methods hard-code the vanilla set and end in `throw new NotImplementedException()`**:
  - `JobGiver_Work.GetPriority`
  - `JobGiver_GetRest.GetPriority`

  A new block needs a prefix on each that answers for it. `ThinkNode_Priority_GetJoy.GetPriority` throws too, but it returns 0 first when `allowJoy` is false.
- The picker is hard-coded: `TimeAssignmentSelector.DrawTimeAssignmentSelectorGrid(Rect)`, called by `MainTabWindow_Schedule` with a 191×65 rect.
  - It draws cells left to right, each half the rect wide and half its height: 4 vanilla cells, or 5 with Royalty.
  - A postfix draws the extra cell at the next x offset and sets `TimeAssignmentSelector.selectedAssignment` when it's clicked. The vanilla per-cell method is private, so write your own.
  - Another mod that adds a cell the same way will overlap ours.

## Making pawns use the block

- Add a `ThinkNode_JobGiver` to the **`MainColonistBehaviorCore`** subtree (`SubTrees_Misc.xml`) with a PatchOperationInsert after `li[@Class="JobGiver_Meditate"]`. Player colonists run that subtree. The similar-looking needs sorter inside `Humanlike` itself only serves non-colonist pawns, so a node patched in there never runs for your colonists.
- Return priority 9 when `pawn.timetable.CurrentAssignment` is the block, the same as Meditate. Work runs at 2 in Meditate hours.

## Save risk

`times` is saved with `LookMode.Undefined`, which means by def name. If the mod is removed, those hours load as null, and `CurrentAssignment` then returns null to code that doesn't expect it. Vanilla only repairs Meditate (when Royalty is inactive), in `Pawn_TimetableTracker.ExposeData`. Tell players to repaint the hours to "Anything" before removing the mod.

Rim PMC: `PMC_Drill` in `mod/Common/Defs/Misc/PMC_TimeAssignments.xml` and `src/PMC/Patches/Patches_DrillTimetable.cs`.
