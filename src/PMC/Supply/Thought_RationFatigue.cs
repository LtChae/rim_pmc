using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// One memory that worsens with every ration eaten and eases back a stage for each
    /// <c>durationDays</c> without one, so a steady diet of rations settles at the worst stage.
    /// </summary>
    public class Thought_RationFatigue : Thought_Memory
    {
        public override bool TryMergeWithExistingMemory(out bool showBubble)
        {
            // By def, not group: thoughts only group with the same stage, and the existing one has moved on.
            Thought_Memory existing = pawn.needs.mood.thoughts.memories.OldestMemoryOfDef(def);
            if (existing == null)
            {
                showBubble = true;
                return false;
            }
            int next = existing.CurStageIndex + 1;
            showBubble = next < def.stages.Count;
            if (showBubble)
            {
                existing.SetForcedStage(next);
            }
            existing.Renew();
            return true;
        }

        public override void ThoughtInterval()
        {
            base.ThoughtInterval();
            if (age > DurationTicks && CurStageIndex > 0)
            {
                SetForcedStage(CurStageIndex - 1);
                Renew();
            }
        }
    }
}
