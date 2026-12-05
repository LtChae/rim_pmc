using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Entitlement, not shipments: HQ computes the authorized stock from headcount and drop-pods only the
    /// shortfall to the unit's drop point (see DropPoint). Followers are never counted.
    /// </summary>
    public static class SupplyDrops
    {
        /// <summary>Scales every shortfall by the unit's standing with HQ. A Logistics plan narrows the loss from poor standing.</summary>
        public static float StandingFactor => 1f - (1f - Standing.SupplyFactor) * PlanManager.StandingShortfallFactor();

        /// <summary>Delivers to every player home map that has a drop point. Returns the number of items dropped.</summary>
        public static int DeliverAll(bool sendLetter = true, bool instant = false)
        {
            List<Map> dropMaps = DropMaps();
            if (dropMaps.Count == 0)
                return 0;

            Dictionary<Map, int> headcount = Headcount(dropMaps);
            int total = 0;
            foreach (Map map in dropMaps)
                total += Deliver(map, headcount[map], sendLetter, instant);
            return total;
        }

        /// <summary>
        /// Members HQ supplies, per drop map. Members are counted where they are; anyone off-map (caravans,
        /// deployments) counts for the first drop map. An understrength command gets no coverage for soldiers beyond its capacity.
        /// </summary>
        public static Dictionary<Map, int> Headcount(List<Map> dropMaps)
        {
            var headcount = new Dictionary<Map, int>();
            foreach (Map map in dropMaps)
                headcount[map] = 0;
            int soldierAllowance = CommandState.Current?.Understrength == true ? Capacity.Total() : int.MaxValue;
            // Snapshot: PawnsFinder refills one shared list on every access, and the checks below read it again.
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.ToList())
            {
                if (!Membership.CountsTowardCapacity(pawn))
                    continue;
                if (Membership.IsSoldier(pawn) && !CommandState.IsActingCommander(pawn) && soldierAllowance-- <= 0)
                    continue;
                headcount[SupplyMapFor(pawn, dropMaps)]++;
            }
            return headcount;
        }

        /// <summary>Player home maps with a drop point, in map order (the first one supplies everyone off-map).</summary>
        public static List<Map> DropMaps() => Find.Maps.Where(m => m.IsPlayerHome && DropPoint(m) != null).ToList();

        /// <summary>
        /// The drop map that supplies this pawn: the one it is on, else the first drop map (caravans, deployments,
        /// shuttles in flight). Without drop maps, the map it is on.
        /// </summary>
        public static Map SupplyMapFor(Pawn pawn, List<Map> dropMaps)
        {
            Map held = pawn.MapHeld;
            if (held != null && dropMaps.Contains(held))
                return held;
            return dropMaps.Count > 0 ? dropMaps[0] : held;
        }

        /// <summary>
        /// Where HQ drops supplies on a map: a powered orbital trade beacon, else a powered ship landing beacon
        /// (Royalty), else the unit colors (only under open sky). Null if the map has none of them.
        /// </summary>
        public static Building DropPoint(Map map)
        {
            return PoweredBeacon(map, ThingDefOf.OrbitalTradeBeacon)
                ?? PoweredBeacon(map, ThingDefOf.ShipLandingBeacon)
                ?? map.listerBuildings.AllBuildingsColonistOfDef(PMC_DefOf.PMC_Flagpole).FirstOrDefault(CompUnitColors.Usable);
        }

        private static Building PoweredBeacon(Map map, ThingDef def)
        {
            if (def == null)
                return null;
            return map.listerBuildings.AllBuildingsColonistOfDef(def).FirstOrDefault(b => b.TryGetComp<CompPowerTrader>()?.PowerOn ?? true);
        }

        /// <param name="instant">Place items directly instead of by drop pod (self-test).</param>
        private static int Deliver(Map map, int members, bool sendLetter, bool instant)
        {
            if (members <= 0)
                return 0;
            var things = new List<Thing>();
            foreach (SupplyForecastLine line in Forecast(map, members))
            {
                int shortfall = GenMath.RoundRandom(line.wouldDrop);
                if (shortfall > 0)
                    MakeThings(line.entry, shortfall, things);
            }
            if (things.Count == 0)
                return 0;

            Building dropPoint = DropPoint(map);
            if (!DropCellFinder.TryFindDropSpotNear(dropPoint.Position, map, out IntVec3 cell, allowFogged: false, canRoofPunch: false))
                cell = DropCellFinder.TradeDropSpot(map);
            int count = things.Sum(t => t.stackCount);
            if (instant)
            {
                foreach (Thing thing in things)
                    GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near);
            }
            else
            {
                DropPodUtility.DropThingGroupsNear(cell, map, new List<List<Thing>> { things }, forbid: false, canRoofPunch: false, faction: PMCFaction.Faction);
            }
            if (sendLetter)
            {
                Find.LetterStack.ReceiveLetter("PMC_SupplyDropLabel".Translate(), "PMC_SupplyDropText".Translate(members, Summary(things)),
                    LetterDefOf.PositiveEvent, new TargetInfo(cell, map));
            }
            PMCMod.Debug($"supply drop on {map}: {count} items for {members} members");
            return count;
        }

        /// <summary>
        /// What a drop to this map would bring now, per entitlement line: the authorized stock, the issued stock on
        /// hand, and the shortfall after the standing factor (unrounded; the drop rounds it at random).
        /// </summary>
        public static List<SupplyForecastLine> Forecast(Map map, int members)
        {
            List<SupplyEntry> entitled = Entitlement.CurrentLines;
            Dictionary<ThingDef, int> stock = CountIssuedStock(map, entitled);
            float standing = StandingFactor;
            var lines = new List<SupplyForecastLine>();
            foreach (SupplyEntry entry in entitled)
            {
                float authorized = entry.perMember * members;
                stock.TryGetValue(entry.thing, out int have);
                lines.Add(new SupplyForecastLine
                {
                    entry = entry,
                    authorized = authorized,
                    onHand = have,
                    wouldDrop = Mathf.Max(0f, (authorized - have) * standing)
                });
            }
            return lines;
        }

        private static void MakeThings(SupplyEntry line, int count, List<Thing> into)
        {
            while (count > 0)
            {
                Thing thing = ThingMaker.MakeThing(line.thing, line.stuff ?? (line.thing.MadeFromStuff ? GenStuff.DefaultStuffFor(line.thing) : null));
                thing.stackCount = System.Math.Min(count, line.thing.stackLimit);
                thing.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal, ArtGenerationContext.Outsider);
                CompIssued.MarkIssued(thing);
                DyeUniform(thing);
                count -= thing.stackCount;
                into.Add(thing);
            }
        }

        /// <summary>
        /// Gives issued apparel the employer's color (or the entitlement's fallback uniform color), where the apparel
        /// can be colored at all.
        /// </summary>
        public static void DyeUniform(Thing thing)
        {
            if (thing is Apparel && thing.TryGetComp<CompColorable>() != null)
                thing.SetColor(UniformColor, reportFailure: false);
        }

        public static Color UniformColor
        {
            get
            {
                Faction employer = ServiceContract.Current?.Employer;
                return employer != null ? CompanyColors.Of(employer) : Entitlement.Def.uniformColor;
            }
        }

        /// <summary>
        /// Issued items already held by the unit for this map: loose on the map, plus worn, equipped and carried by
        /// the pawns it supplies (see SupplyMapFor), so kit away in a caravan or on another map is not sent again.
        /// </summary>
        public static Dictionary<ThingDef, int> CountIssuedStock(Map map) => CountIssuedStock(map, Entitlement.CurrentLines);

        /// <param name="lines">The supplied lines whose loose stock on the map is counted.</param>
        public static Dictionary<ThingDef, int> CountIssuedStock(Map map, List<SupplyEntry> lines)
        {
            var stock = new Dictionary<ThingDef, int>();
            void Add(Thing t)
            {
                if (t == null || !CompIssued.IsIssued(t))
                    return;
                stock.TryGetValue(t.def, out int n);
                stock[t.def] = n + t.stackCount;
            }

            foreach (SupplyEntry line in lines)
            {
                foreach (Thing t in map.listerThings.ThingsOfDef(line.thing))
                    Add(t);
            }
            List<Map> dropMaps = DropMaps();
            // Snapshot: PawnsFinder refills one shared list on every access.
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.ToList())
            {
                if (!pawn.RaceProps.Humanlike || SupplyMapFor(pawn, dropMaps) != map)
                    continue;
                if (pawn.apparel != null)
                {
                    foreach (Apparel a in pawn.apparel.WornApparel)
                        Add(a);
                }
                if (pawn.equipment != null)
                {
                    foreach (ThingWithComps eq in pawn.equipment.AllEquipmentListForReading)
                        Add(eq);
                }
                if (pawn.inventory != null)
                {
                    foreach (Thing t in pawn.inventory.innerContainer)
                        Add(t);
                }
                Add(pawn.carryTracker?.CarriedThing);
            }
            return stock;
        }

        private static string Summary(List<Thing> things)
        {
            return string.Join("\n", things
                .GroupBy(t => t.def)
                .Select(g => "  - " + g.Key.LabelCap + " x" + g.Sum(t => t.stackCount)));
        }
    }

    /// <summary>One line of a supply forecast (see SupplyDrops.Forecast).</summary>
    public class SupplyForecastLine
    {
        public SupplyEntry entry;
        public float authorized;
        public int onHand;
        public float wouldDrop;
    }
}
