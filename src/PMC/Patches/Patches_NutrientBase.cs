using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The "company stock in the meal" memory, as food choice sees it.
    /// Nutrient paste tastes of nothing, so a protein or vegetable base in it is not noticed: drops the memory for
    /// paste meals and dispensers. Cooked meals keep it, but only once: vanilla adds one entry per ingredient, and
    /// FoodOptimality scores each entry, so a meal with both bases ranked below raw food.
    /// </summary>
    [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.ThoughtsFromIngesting))]
    public static class Patch_FoodUtility_ThoughtsFromIngesting
    {
        public static void Postfix(ThingDef foodDef, List<FoodUtility.ThoughtFromIngesting> __result)
        {
            if (foodDef == ThingDefOf.MealNutrientPaste)
            {
                __result.RemoveAll(t => t.thought == PMC_DefOf.PMC_AteNutrientBase);
                return;
            }
            bool seen = false;
            for (int i = 0; i < __result.Count; i++)
            {
                if (__result[i].thought != PMC_DefOf.PMC_AteNutrientBase)
                    continue;
                if (seen)
                    __result.RemoveAt(i--);
                seen = true;
            }
        }
    }
}
