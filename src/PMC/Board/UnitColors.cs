using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// The unit colors are company property: HQ issues one set per unit (with the founding officer, or the scenario),
    /// the unit can't build, deconstruct or sell them, and losing them costs standing until HQ sends a replacement.
    /// </summary>
    public static class UnitColors
    {
        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        /// <summary>A fresh set of colors, packed for delivery.</summary>
        public static Thing MakeMinified()
        {
            ThingDef def = PMC_DefOf.PMC_Flagpole;
            Thing colors = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            colors.SetFaction(Faction.OfPlayer);
            return colors.MakeMinified();
        }

        /// <summary>
        /// Whether the unit still has a set of colors anywhere: built or packed, on its maps, in caravans or in
        /// transporters in flight. <paramref name="except"/> is a set being destroyed right now.
        /// </summary>
        public static bool HeldByUnit(Thing except = null)
        {
            bool IsColors(Thing t) => t != null && t != except && !t.Destroyed && t.def == PMC_DefOf.PMC_Flagpole
                && (t.Faction == null || t.Faction.IsPlayer);
            bool Holds(Thing t) => IsColors(t) || (t is MinifiedThing m && !m.Destroyed && IsColors(m.InnerThing));

            var things = new List<Thing>();
            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome)
                    continue;
                if (map.listerBuildings.AllBuildingsColonistOfDef(PMC_DefOf.PMC_Flagpole).Any(IsColors))
                    return true;
                ThingOwnerUtility.GetAllThingsRecursively(map, ThingRequest.ForGroup(ThingRequestGroup.MinifiedThing), things);
                if (things.Any(Holds))
                    return true;
            }
            foreach (WorldObject obj in Find.WorldObjects.AllWorldObjects)
            {
                if (!(obj is IThingHolder holder) || obj.Faction == null || !obj.Faction.IsPlayer)
                    continue;
                ThingOwnerUtility.GetAllThingsRecursively(holder, things);
                if (things.Any(Holds))
                    return true;
            }
            return false;
        }

        /// <summary>A set of the unit's colors was destroyed: HQ docks standing and schedules a replacement.</summary>
        public static void Notify_Destroyed(Thing colors)
        {
            if (Current.ProgramState != ProgramState.Playing || !ServiceContract.Signed)
                return;
            if (colors.Faction != null && !colors.Faction.IsPlayer)
                return;
            Standing.Penalize(Tuning.penaltyColorsLost, "PMC_StandingReason_ColorsLost");
            CommandState.Current?.ScheduleColorsReplacement();
        }

        /// <summary>The home map HQ delivers to: the one with the most colonists.</summary>
        public static Map DeliveryMap() => Find.Maps.Where(m => m.IsPlayerHome).OrderByDescending(m => m.mapPawns.FreeColonistsCount).FirstOrDefault();

        /// <summary>Drops a replacement set at the base. Returns false if there is no home map to drop on.</summary>
        /// <param name="instant">Place it directly instead of by drop pod (self-test).</param>
        public static bool DeliverReplacement(bool instant = false)
        {
            Map map = DeliveryMap();
            if (map == null)
                return false;
            Building dropPoint = SupplyDrops.DropPoint(map);
            IntVec3 cell = IntVec3.Invalid;
            if (dropPoint != null)
                DropCellFinder.TryFindDropSpotNear(dropPoint.Position, map, out cell, allowFogged: false, canRoofPunch: false);
            if (!cell.IsValid)
                cell = DropCellFinder.TradeDropSpot(map);
            Thing colors = MakeMinified();
            if (instant)
                GenPlace.TryPlaceThing(colors, cell, map, ThingPlaceMode.Near);
            else
                DropPodUtility.DropThingsNear(cell, map, new[] { colors }, forbid: false, canRoofPunch: false, faction: PMCFaction.Faction);
            Find.LetterStack.ReceiveLetter("PMC_ColorsReplacedLabel".Translate(), "PMC_ColorsReplacedText".Translate(),
                LetterDefOf.NeutralEvent, new TargetInfo(cell, map));
            PMCMod.Debug($"replacement colors delivered to {map}");
            return true;
        }
    }
}
