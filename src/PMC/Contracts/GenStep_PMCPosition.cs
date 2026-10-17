using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The contested position of a Hold Position site: a square ring of sandbags at the map center, open in the
    /// middle of each side. Cells that are blocked or impassable are left as they are.
    /// </summary>
    public class GenStep_PMCPosition : GenStep
    {
        public int radius = 6;
        public int gapHalfWidth = 1;

        public override int SeedPart => 518043922;

        public override void Generate(Map map, GenStepParams parms)
        {
            ThingDef sandbags = ThingDefOf.Sandbags;
            ThingDef cloth = ThingDefOf.Cloth;
            IntVec3 center = map.Center;
            int placed = 0;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    bool onRing = System.Math.Abs(dx) == radius || System.Math.Abs(dz) == radius;
                    bool inGap = System.Math.Abs(dx) <= gapHalfWidth || System.Math.Abs(dz) <= gapHalfWidth;
                    if (!onRing || inGap)
                        continue;
                    IntVec3 cell = center + new IntVec3(dx, 0, dz);
                    if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetEdifice(map) != null || cell.GetFirstItem(map) != null)
                        continue;
                    cell.GetPlant(map)?.Destroy();
                    GenSpawn.Spawn(ThingMaker.MakeThing(sandbags, cloth), cell, map);
                    placed++;
                }
            }
            PMCMod.Debug($"hold position: {placed} sandbags around {center}");
        }
    }
}
