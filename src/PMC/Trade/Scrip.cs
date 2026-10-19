using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Company scrip: the employer pays in it instead of reward items, and its traders take it instead of silver.
    /// One scrip is worth one silver.
    /// </summary>
    public static class Scrip
    {
        public static ThingDef Def => PMC_DefOf.PMC_Scrip;

        /// <summary><paramref name="count"/> scrip, split into full stacks.</summary>
        public static List<Thing> MakeStacks(int count)
        {
            var stacks = new List<Thing>();
            while (count > 0)
            {
                Thing stack = ThingMaker.MakeThing(Def);
                stack.stackCount = Mathf.Min(count, Def.stackLimit);
                count -= stack.stackCount;
                stacks.Add(stack);
            }
            return stacks;
        }

        /// <summary>
        /// Swaps the item rewards in one reward option for a single scrip reward of the same market value (rounded
        /// randomly to whole scrip). Troop, goodwill and favor rewards stay as they are. Returns the scrip paid.
        /// </summary>
        public static int Convert(List<Reward> rewards)
        {
            if (rewards == null)
                return 0;
            float value = 0f;
            int first = -1;
            for (int i = rewards.Count - 1; i >= 0; i--)
            {
                if (!(rewards[i] is Reward_Items items))
                    continue;
                // The replaced things were never spawned; like vanilla's discarded reward candidates, they're just dropped.
                value += items.TotalMarketValue;
                rewards.RemoveAt(i);
                first = i;
            }
            if (first < 0)
                return 0;
            int count = GenMath.RoundRandom(value);
            if (count <= 0)
                return 0;
            var scrip = new Reward_Items();
            scrip.items.AddRange(MakeStacks(count));
            rewards.Insert(Mathf.Min(first, rewards.Count), scrip);
            return count;
        }

        public static int CountIn(IEnumerable<Thing> things)
        {
            int count = 0;
            foreach (Thing thing in things)
            {
                if (thing.def == Def)
                    count += thing.stackCount;
            }
            return count;
        }
    }
}
