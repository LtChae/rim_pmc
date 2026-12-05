using RimWorld;

namespace PMC
{
    /// <summary>Costs the unit a little standing when HQ's offer lapses without anyone accepting it.</summary>
    public class QuestPart_PMCIgnoredPenalty : QuestPart
    {
        public override void Notify_PreCleanup()
        {
            base.Notify_PreCleanup();
            if (quest.State == QuestState.EndedOfferExpired)
                Standing.Penalize(Standing.Tuning.penaltyIgnoredMission, "PMC_StandingReason_MissionIgnored");
        }
    }
}
