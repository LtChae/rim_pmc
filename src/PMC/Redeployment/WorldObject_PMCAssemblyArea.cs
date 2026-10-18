using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// Marks the center of a redeployment area on the world map and draws its radius when selected. It doesn't
    /// block settling or landing on its tile.
    /// </summary>
    public class WorldObject_PMCAssemblyArea : WorldObject
    {
        public int radius = 3;

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            GenDraw.DrawWorldRadiusRing(Tile, radius);
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            string line = "PMC_AssemblyAreaInspect".Translate(radius.Named("RADIUS"));
            return text.NullOrEmpty() ? line : text + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref radius, "radius", 3);
        }
    }
}
