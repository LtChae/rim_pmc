using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Nutrient paste tastes of nothing, so a protein or vegetable base in it is not noticed: drops the
    /// "company stock in the meal" memory for paste meals and dispensers. Cooked meals keep it.
    /// </summary>
    [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.ThoughtsFromIngesting))]
    public static class Patch_FoodUtility_ThoughtsFromIngesting
    {
        public static void Postfix(ThingDef foodDef, List<FoodUtility.ThoughtFromIngesting> __result)
        {
            if (foodDef == ThingDefOf.MealNutrientPaste)
                __result.RemoveAll(t => t.thought == PMC_DefOf.PMC_AteNutrientBase);
        }
    }
}
