using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// A vanilla walled outpost (GenStep_Outpost) that remembers where it stands, then places the site part's
    /// objectives inside it: supply caches anywhere in the compound, a command post near its center.
    /// </summary>
    public class GenStep_PMCOutpost : GenStep_Outpost
    {
        /// <summary>MapGenerator variable holding the outpost's rect.</summary>
        public const string RectVar = "PMC_OutpostRect";

        public override int SeedPart => 715304221;

        public override void Generate(Map map, GenStepParams parms)
        {
            List<CellRect> used = MapGenerator.GetOrGenerateVar<List<CellRect>>("UsedRects");
            int before = used.Count;
            base.Generate(map, parms);
            CellRect rect = used.Count > before ? used[used.Count - 1] : CellRect.CenteredOn(map.Center, size / 2);
            MapGenerator.SetVar(RectVar, rect);
            if (parms.sitePart?.things != null)
                PlaceObjectives(map, parms.sitePart, rect);
        }

        private static void PlaceObjectives(Map map, SitePart part, CellRect rect)
        {
            Faction faction = map.ParentFaction;
            foreach (Thing thing in part.things.ToList())
            {
                part.things.Remove(thing);
                bool central = thing.def.size.x > 1 || thing.def == PMC_DefOf.PMC_EnemyCommandPost;
                IntVec3 cell = FindCell(map, rect, thing.def, central);
                if (!cell.IsValid)
                {
                    Log.Warning($"[PMC] no room for {thing.def.defName} in the outpost");
                    cell = CellFinder.RandomClosewalkCellNear(rect.CenterCell, map, 10);
                }
                ClearFor(map, thing.def, cell);
                if (faction != null && thing.def.CanHaveFaction)
                    thing.SetFaction(faction);
                GenSpawn.Spawn(thing, cell, map, thing.def.defaultPlacingRot);
            }
        }

        private static IntVec3 FindCell(Map map, CellRect rect, ThingDef def, bool central)
        {
            CellRect inner = rect.ContractedBy(2);
            IEnumerable<IntVec3> cells = central
                ? inner.Cells.OrderBy(c => c.DistanceToSquared(rect.CenterCell)).Take(80)
                : inner.Cells.InRandomOrder();
            foreach (IntVec3 c in cells)
            {
                CellRect occupied = GenAdj.OccupiedRect(c, def.defaultPlacingRot, def.size);
                if (occupied.InBounds(map) && occupied.Cells.All(x => x.Standable(map) && x.GetEdifice(map) == null && x.GetFirstItem(map) == null))
                    return c;
            }
            // Nothing free: take any walkable cell and clear it.
            return inner.Cells.Where(c => GenAdj.OccupiedRect(c, def.defaultPlacingRot, def.size).Cells.All(x => x.InBounds(map) && x.Walkable(map)))
                .OrderBy(c => c.DistanceToSquared(rect.CenterCell)).DefaultIfEmpty(IntVec3.Invalid).First();
        }

        private static void ClearFor(Map map, ThingDef def, IntVec3 cell)
        {
            foreach (IntVec3 c in GenAdj.OccupiedRect(cell, def.defaultPlacingRot, def.size))
            {
                foreach (Thing t in c.GetThingList(map).ToList())
                {
                    if (t.def.category == ThingCategory.Item || t.def.category == ThingCategory.Building && t.def.destroyable)
                        t.Destroy();
                }
            }
        }
    }

    /// <summary>Depot strike: the outpost's supply caches, made with the site so the quest can tag them.</summary>
    public class SitePartWorker_PMCDepot : SitePartWorker_Outpost
    {
        public override void Init(Site site, SitePart sitePart)
        {
            base.Init(site, sitePart);
            sitePart.things = new ThingOwner<Thing>(sitePart);
            int count = Mathf.Max(1, sitePart.parms.stabilizerCount);
            for (int i = 0; i < count; i++)
                sitePart.things.TryAdd(ThingMaker.MakeThing(PMC_DefOf.PMC_EnemySupplyCache));
        }
    }

    /// <summary>The enemy FOB: its command post, made with the site so the quest can tag it.</summary>
    public class SitePartWorker_PMCEnemyFOB : SitePartWorker_Outpost
    {
        public override void Init(Site site, SitePart sitePart)
        {
            base.Init(site, sitePart);
            sitePart.things = new ThingOwner<Thing>(sitePart);
            sitePart.things.TryAdd(ThingMaker.MakeThing(PMC_DefOf.PMC_EnemyCommandPost));
        }
    }

    /// <summary>
    /// An enemy FOB's command post. A company's shows its unit colors; any faction's takes its owner's color.
    /// </summary>
    public class Building_PMCCommandPost : Building
    {
        public override Color DrawColor
        {
            get => Faction != null && !Faction.IsPlayer ? Faction.Color : base.DrawColor;
            set => base.DrawColor = value;
        }
    }

    /// <summary>
    /// The enemy FOB, as Reconnaissance marked it on the world map. Only a marker: it can't be entered until HQ
    /// authorizes the assault, which opens a site on this tile.
    /// </summary>
    public class WorldObject_PMCEnemyFOB : WorldObject
    {
        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            CampaignManager manager = CampaignManager.Current;
            string line = manager != null && manager.OnLastStage && manager.StageUnlocked
                ? "PMC_EnemyFOBAuthorized".Translate()
                : "PMC_EnemyFOBNotAuthorized".Translate();
            return text.NullOrEmpty() ? line : text + "\n" + line;
        }
    }
}
