using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Unit members are unsettled while the command is understrength.</summary>
    public class ThoughtWorker_Understrength : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            return CommandState.Current?.Understrength == true && Membership.IsMember(p);
        }
    }
}
