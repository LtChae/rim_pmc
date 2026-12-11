using System;
using System.Collections.Generic;
using System.Xml;
using HarmonyLib;
using Verse;

namespace PMC
{
    /// <summary>
    /// Maps removed defNames in older saves to current defs, so loading them logs no "Could not load reference" error.
    /// Vanilla only asks converters when a save comes from a different game version or mod list.
    /// </summary>
    public class PMCBackCompatibility : BackCompatibilityConverter
    {
        /// <summary>Removed ThingDef -> current ThingDef.</summary>
        private static readonly Dictionary<string, string> ThingDefs = new Dictionary<string, string>
        {
            // The obstacle course (removed 2026-12-04) was never buildable, but stockpile filters that allow
            // BuildingsMisc listed it. The sparring dummy is in the same category, so those filters keep their meaning.
            { "PMC_ObstacleCourse", "PMC_SparringDummy" },
        };

        public static void Register()
        {
            var chain = (List<BackCompatibilityConverter>)AccessTools.Field(typeof(BackCompatibility), "conversionChain").GetValue(null);
            chain.Add(new PMCBackCompatibility());
        }

        public override bool AppliesToVersion(int majorVer, int minorVer) => true;

        public override string BackCompatibleDefName(Type defType, string defName, bool forDefInjections = false, XmlNode node = null) =>
            typeof(ThingDef).IsAssignableFrom(defType) && ThingDefs.TryGetValue(defName, out string current) ? current : null;

        public override Type GetBackCompatibleType(Type baseType, string providedClassName, XmlNode node) => null;

        public override void PostExposeData(object obj)
        {
        }
    }
}
