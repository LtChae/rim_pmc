using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// While the colony is signed, the employer's traders (the quartermaster ship, its caravans and its settlements)
    /// trade in scrip instead of silver. Every other trader, and the employer before signing, uses silver as usual
    /// and won't take scrip. See Patches_ScripCurrency.
    /// </summary>
    public static class ScripTrade
    {
        public static bool UsesScrip(ITrader trader) => trader != null && PMCFaction.IsEmployer(trader.Faction);

        /// <summary>The open trade session is with a scrip trader.</summary>
        public static bool Active => TradeSession.Active && UsesScrip(TradeSession.trader);

        /// <summary>
        /// The trader's silver becomes scrip one for one, so it has scrip to pay for what it buys. Settlements and
        /// caravans restock with silver; this runs when each trade opens.
        /// </summary>
        public static int ConvertTraderSilver(ITrader trader)
        {
            List<Thing> silver = (trader.Goods ?? Enumerable.Empty<Thing>()).Where(t => t.def == ThingDefOf.Silver).ToList();
            int converted = 0;
            foreach (Thing stack in silver)
            {
                ThingOwner owner = stack.holdingOwner;
                if (owner == null)
                    continue;
                int count = stack.stackCount;
                owner.Remove(stack);
                stack.Destroy();
                foreach (Thing scrip in Scrip.MakeStacks(count))
                {
                    if (!owner.TryAdd(scrip))
                        scrip.Destroy();
                }
                converted += count;
            }
            if (converted > 0)
                PMCMod.Debug($"{trader.TraderName}: {converted} silver became scrip");
            return converted;
        }
    }
}
