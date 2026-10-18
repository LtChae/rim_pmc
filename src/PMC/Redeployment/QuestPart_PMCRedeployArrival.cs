using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Watches for the unit to arrive: a player home within the assembly area holding enough of the unit's members.
    /// Completes with the new base as SUBJECT. Any home counts (a settled caravan, a landed gravship, a modded
    /// transport), which is what lets the player choose their own way there. Removes the area marker at cleanup.
    /// </summary>
    public class QuestPart_PMCRedeployArrival : QuestPartActivable
    {
        public const int CheckInterval = 250;

        public WorldObject_PMCAssemblyArea area;
        public float memberFraction = 0.75f;

        public override void QuestPartTick()
        {
            base.QuestPartTick();
            if (Find.TickManager.TicksGame % CheckInterval == 0)
                CheckNow();
        }

        /// <summary>Completes the part if the unit has arrived.</summary>
        public void CheckNow()
        {
            Map home = State == QuestPartState.Enabled ? ArrivedAt() : null;
            if (home != null)
                Complete(home.Parent.Named("SUBJECT"));
        }

        /// <summary>The home in the area holding enough members, or null.</summary>
        public Map ArrivedAt()
        {
            if (area == null || !area.Spawned)
                return null;
            int needed = MembersNeeded(memberFraction);
            if (needed <= 0)
                return null;
            return Find.Maps.FirstOrDefault(m => m.IsPlayerHome && Redeployment.WithinArea(m.Tile, area.Tile, area.radius)
                && QuestPart_PMCSplitPerformance.Participants(m).Count >= needed);
        }

        /// <summary>How many of the unit's living, free members must be on the new base.</summary>
        public static int MembersNeeded(float fraction)
        {
            int members = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Count(Membership.IsMember);
            return members == 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(members * fraction));
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (area != null && area.Spawned)
                area.Destroy();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref area, "area");
            Scribe_Values.Look(ref memberFraction, "memberFraction", 0.75f);
        }
    }
}
