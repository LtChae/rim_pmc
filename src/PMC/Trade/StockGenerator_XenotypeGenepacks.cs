using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// Genepacks holding every gene of one xenotype, so one pack assembles the whole xenotype. countRange is the
    /// number of packs. Handles every genepack, so the trader buys any back. Biotech only.
    /// </summary>
    public class StockGenerator_XenotypeGenepacks : StockGenerator
    {
        public XenotypeDef xenotype;

        public override IEnumerable<string> ConfigErrors(TraderKindDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (xenotype == null)
                yield return "StockGenerator_XenotypeGenepacks needs a xenotype";
        }

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            if (!ModsConfig.BiotechActive)
                yield break;
            int count = countRange.RandomInRange;
            for (int i = 0; i < count; i++)
            {
                var pack = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack);
                pack.Initialize(xenotype.genes);
                pack.GeneSet.SetNameDirect("PMC_XenotypeGenepackName".Translate(xenotype.label.Named("XENOTYPE")));
                yield return pack;
            }
        }

        public override bool HandlesThingDef(ThingDef def) => def == ThingDefOf.Genepack;
    }
}
