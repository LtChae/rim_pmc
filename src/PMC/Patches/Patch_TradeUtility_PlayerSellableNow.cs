using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Issued gear is company property: no trader buys it, the quartermaster included. Otherwise a unit could sell each
    /// supply drop straight back. Every trade (orbital, caravan, visitor) asks PlayerSellableNow per thing.
    /// </summary>
    [HarmonyPatch(typeof(TradeUtility), nameof(TradeUtility.PlayerSellableNow))]
    public static class Patch_TradeUtility_PlayerSellableNow
    {
        public static void Postfix(Thing t, ref bool __result)
        {
            if (__result && t != null && CompIssued.IsIssued(t.GetInnerIfMinified()))
                __result = false;
        }
    }
}
