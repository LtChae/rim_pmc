using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// HQ's redeployment orders. HQ moves the unit only once a campaign is won (CampaignManager calls IssueNow), one
    /// order at a time. Letting an offered order lapse costs standing; failing an accepted one costs more (the quest's
    /// own failure penalty).
    /// </summary>
    public class Redeployment : IExposable
    {
        private Quest pendingOrder;

        public static Redeployment Current => PMCGameComponent.Instance?.Redeploy;

        public static ContractTuning Tuning => ContractTuning.For(PMC_DefOf.PMC_Redeployment);

        public Quest PendingOrder => pendingOrder;

        /// <summary>The player home with the most members (where the order is issued and shuttles land).</summary>
        public static Map HomeMap() =>
            Find.Maps.Where(m => m.IsPlayerHome).OrderByDescending(m => QuestPart_PMCSplitPerformance.Participants(m).Count).FirstOrDefault();

        /// <summary>Whether a tile lies within the area around a center tile (same layer only).</summary>
        public static bool WithinArea(PlanetTile tile, PlanetTile center, int radius) =>
            tile.Valid && center.Valid && tile.Layer == center.Layer && Find.WorldGrid.ApproxDistanceInTiles(tile, center) <= radius;

        /// <summary>Settles the open order once it has ended: a lapsed offer costs standing.</summary>
        public void Update(int now)
        {
            if (pendingOrder == null)
                return;
            switch (pendingOrder.State)
            {
                case QuestState.NotYetAccepted:
                case QuestState.Ongoing:
                    return;
                case QuestState.EndedOfferExpired:
                    Standing.Penalize(Tuning.refusePenalty, "PMC_StandingReason_OrderRefused");
                    break;
            }
            pendingOrder = null;
        }

        /// <summary>Issues an order now. Null if it can't run.</summary>
        public Quest Offer()
        {
            Quest quest = Contracts.Generate(PMC_DefOf.PMC_Redeployment, sendLetter: true);
            if (quest != null)
            {
                pendingOrder = quest;
                PMCMod.Debug("redeployment ordered");
            }
            return quest;
        }

        /// <summary>
        /// A won campaign moves the unit: issues an order now, or returns the one already open. Null when the unit is
        /// too small for an order or none can run.
        /// </summary>
        public Quest IssueNow()
        {
            if (pendingOrder != null && (pendingOrder.State == QuestState.NotYetAccepted || pendingOrder.State == QuestState.Ongoing))
                return pendingOrder;
            // An order that ended since the last check is resolved first (a lapsed one still costs standing).
            Update(Find.TickManager.TicksGame);
            int members = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Count(Membership.IsMember);
            if (members < Tuning.minMembers)
                return null;
            return Offer();
        }

        public void ExposeData()
        {
            // Saves from before campaign-only orders also hold "nextOrderTick" (the old timed schedule); it is ignored.
            Scribe_References.Look(ref pendingOrder, "pendingOrder");
        }
    }
}
