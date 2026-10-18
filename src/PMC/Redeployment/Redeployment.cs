using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// HQ's redeployment orders. One order at a time, on its own schedule. Letting an offered order lapse costs
    /// standing; failing an accepted one costs more (the quest's own failure penalty).
    /// </summary>
    public class Redeployment : IExposable
    {
        public const int NotScheduled = -1;

        private int nextOrderTick = NotScheduled;
        private Quest pendingOrder;

        public static Redeployment Current => PMCGameComponent.Instance?.Redeploy;

        public static ContractTuning Tuning => ContractTuning.For(PMC_DefOf.PMC_Redeployment);

        public int NextOrderTick => nextOrderTick;

        public Quest PendingOrder => pendingOrder;

        /// <summary>The player home with the most members (where the order is issued and shuttles land).</summary>
        public static Map HomeMap() =>
            Find.Maps.Where(m => m.IsPlayerHome).OrderByDescending(m => QuestPart_PMCSplitPerformance.Participants(m).Count).FirstOrDefault();

        /// <summary>Whether a tile lies within the area around a center tile (same layer only).</summary>
        public static bool WithinArea(PlanetTile tile, PlanetTile center, int radius) =>
            tile.Valid && center.Valid && tile.Layer == center.Layer && Find.WorldGrid.ApproxDistanceInTiles(tile, center) <= radius;

        public void Update(int now)
        {
            if (pendingOrder != null)
            {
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
                nextOrderTick = now + IntervalTicks();
                return;
            }
            if (nextOrderTick == NotScheduled)
            {
                nextOrderTick = now + (int)(Tuning.firstOrderDays * GenDate.TicksPerDay);
                return;
            }
            if (now < nextOrderTick)
                return;
            int members = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Count(Membership.IsMember);
            if (members >= Tuning.minMembers)
                pendingOrder = Offer();
            // No order possible right now (too few members, no area found): look again in a few days.
            if (pendingOrder == null)
                nextOrderTick = now + GenDate.TicksPerDay * 3;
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

        private static int IntervalTicks() => (int)(Tuning.orderIntervalDays.RandomInRange * GenDate.TicksPerDay);

        public void ExposeData()
        {
            Scribe_Values.Look(ref nextOrderTick, "nextOrderTick", NotScheduled);
            Scribe_References.Look(ref pendingOrder, "pendingOrder");
        }
    }
}
