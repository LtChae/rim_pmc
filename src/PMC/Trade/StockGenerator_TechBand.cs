using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// Stock matched by trade tag or thing category, limited to a band of tech levels. Vanilla generators only cap the
    /// top of the band. A def without its own tech level (vanilla turrets) counts at the highest level among its
    /// research prerequisites. The trader buys whatever this would stock, up to <see cref="StockGenerator.maxTechLevelBuy"/>.
    /// </summary>
    public class StockGenerator_TechBand : StockGenerator
    {
        [NoTranslate]
        public string tradeTag;
        public ThingCategoryDef categoryDef;
        public TechLevel minTechLevel = TechLevel.Undefined;
        public bool turretsOnly;
        public IntRange thingDefCountRange = IntRange.One;

        public override IEnumerable<string> ConfigErrors(TraderKindDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (tradeTag.NullOrEmpty() == (categoryDef == null))
                yield return "StockGenerator_TechBand needs exactly one of tradeTag or categoryDef";
        }

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            List<ThingDef> candidates = DefDatabase<ThingDef>.AllDefs
                .Where(d => Matches(d, maxTechLevelGenerate) && d.tradeability.TraderCanSell() && d.PlayerAcquirable)
                .ToList();
            int defs = thingDefCountRange.RandomInRange;
            for (int i = 0; i < defs && candidates.Count > 0; i++)
            {
                ThingDef def = candidates.RandomElement();
                candidates.Remove(def);
                foreach (Thing thing in StockGeneratorUtility.TryMakeForStock(def, RandomCountOf(def), faction))
                    yield return thing;
            }
        }

        public override bool HandlesThingDef(ThingDef thingDef) => thingDef.tradeability != Tradeability.None && Matches(thingDef, maxTechLevelBuy);

        private bool Matches(ThingDef def, TechLevel max)
        {
            if (tradeTag != null ? def.tradeTags == null || !def.tradeTags.Contains(tradeTag) : !def.IsWithinCategory(categoryDef))
                return false;
            if (turretsOnly && (def.building == null || !def.building.IsTurret || !def.Minifiable))
                return false;
            TechLevel tech = EffectiveTechLevel(def);
            return tech != TechLevel.Undefined && tech >= minTechLevel && tech <= max;
        }

        public static TechLevel EffectiveTechLevel(ThingDef def)
        {
            if (def.techLevel != TechLevel.Undefined || def.researchPrerequisites == null)
                return def.techLevel;
            TechLevel highest = TechLevel.Undefined;
            foreach (ResearchProjectDef project in def.researchPrerequisites)
            {
                if (project != null && project.techLevel > highest)
                    highest = project.techLevel;
            }
            return highest;
        }
    }
}
