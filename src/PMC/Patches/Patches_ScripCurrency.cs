using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Scrip replaces silver as the currency while trading with the employer (ScripTrade.Active). Vanilla checks for
    /// silver in three places a deal is put together: Tradeable.IsCurrency, TradeDeal.CurrencyTradeable (which skips
    /// IsCurrency) and the zero-count silver row AddAllTradeables adds for the trader.
    /// </summary>
    [HarmonyPatch(typeof(Tradeable), nameof(Tradeable.IsCurrency), MethodType.Getter)]
    public static class Patch_Tradeable_IsCurrency
    {
        public static void Postfix(Tradeable __instance, ref bool __result)
        {
            if (__instance.IsFavor || !__instance.HasAnyThing)
                return;
            ThingDef def = __instance.ThingDef;
            if (ScripTrade.Active)
                __result = def == Scrip.Def;
            else if (def == Scrip.Def)
                __result = false;
        }
    }

    [HarmonyPatch(typeof(TradeDeal), nameof(TradeDeal.CurrencyTradeable), MethodType.Getter)]
    public static class Patch_TradeDeal_CurrencyTradeable
    {
        public static void Postfix(TradeDeal __instance, ref Tradeable __result)
        {
            if (!ScripTrade.Active || TradeSession.TradeCurrency == TradeCurrency.Favor)
                return;
            __result = __instance.AllTradeables.Find(t => t.HasAnyThing && t.ThingDef == Scrip.Def);
        }
    }

    /// <summary>
    /// With a scrip trader, silver drops out of the deal (it isn't money there, and the trader won't buy it) and the
    /// trader always has a scrip row, even when it holds none.
    /// </summary>
    [HarmonyPatch(typeof(TradeDeal), "AddAllTradeables")]
    public static class Patch_TradeDeal_AddAllTradeables
    {
        private static readonly MethodInfo AddToTradeables = AccessTools.Method(typeof(TradeDeal), "AddToTradeables");

        public static void Postfix(TradeDeal __instance)
        {
            if (!ScripTrade.Active)
                return;
            List<Tradeable> tradeables = __instance.AllTradeables;
            tradeables.RemoveAll(t => t.HasAnyThing && t.ThingDef == ThingDefOf.Silver);
            if (TradeSession.giftMode || tradeables.Exists(t => t.HasAnyThing && t.ThingDef == Scrip.Def))
                return;
            Thing none = ThingMaker.MakeThing(Scrip.Def);
            none.stackCount = 0;
            AddToTradeables.Invoke(__instance, new object[] { none, Transactor.Trader });
        }
    }

    /// <summary>Scrip trades only with scrip traders; to anyone else (modded catch-all stock included) it's worthless.</summary>
    [HarmonyPatch(typeof(TraderKindDef), nameof(TraderKindDef.WillTrade))]
    public static class Patch_TraderKindDef_WillTrade
    {
        public static void Postfix(TraderKindDef __instance, ThingDef td, ref bool __result)
        {
            if (td == Scrip.Def)
                __result = ScripTrade.Active || __instance == PMC_DefOf.PMC_Quartermaster;
            else if (td == ThingDefOf.Silver && ScripTrade.Active)
                __result = false;
        }
    }

    /// <summary>The employer's traders pay out of their silver, which becomes scrip as the trade opens.</summary>
    [HarmonyPatch(typeof(TradeSession), nameof(TradeSession.SetupWith))]
    public static class Patch_TradeSession_SetupWith
    {
        public static void Prefix(ITrader newTrader)
        {
            if (ScripTrade.UsesScrip(newTrader))
                ScripTrade.ConvertTraderSilver(newTrader);
        }
    }
}
