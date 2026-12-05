using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// The unit's standing with HQ is the company's goodwill with the player. It can fall (failed contracts,
    /// harming company people, our own penalties) but never below the floor, so the alliance itself never breaks.
    /// </summary>
    public static class Standing
    {
        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        public static int Value
        {
            get
            {
                Faction pmc = PMCFaction.Faction;
                return pmc == null ? 100 : pmc.GoodwillWith(Faction.OfPlayer);
            }
        }

        /// <summary>Scales supply drops: full at good standing, down to the minimum factor at 0.</summary>
        public static float SupplyFactor
        {
            get
            {
                float t = Mathf.Clamp01(Value / (float)Mathf.Max(1, Tuning.fullSupplyStanding));
                return Mathf.Lerp(Tuning.minSupplyFactor, 1f, t);
            }
        }

        public static void Penalize(int amount, string reasonKey, GlobalTargetInfo? lookTarget = null)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc == null || amount <= 0 || !ServiceContract.Signed)
                return;
            // Set directly: vanilla's TryAffectGoodwillWith scales hits when goodwill is above its natural level,
            // and HQ's penalties should cost exactly what the tuning says.
            int before = Value;
            Set(pmc.BaseGoodwillWith(Faction.OfPlayer) - amount);
            if (Current.ProgramState == ProgramState.Playing && reasonKey != null)
            {
                Messages.Message("PMC_StandingLost".Translate(reasonKey.Translate().Named("REASON"), before.Named("BEFORE"), Value.Named("AFTER")),
                    lookTarget ?? GlobalTargetInfo.Invalid, MessageTypeDefOf.NegativeEvent);
            }
            PMCMod.Debug($"standing {before} -> {Value} ({reasonKey})");
        }

        /// <summary>HQ's thanks (a won campaign): standing rises by exactly <paramref name="amount"/>, up to 100.</summary>
        public static void Raise(int amount)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc == null || amount <= 0 || !ServiceContract.Signed)
                return;
            int before = Value;
            Set(pmc.BaseGoodwillWith(Faction.OfPlayer) + amount);
            PMCMod.Debug($"standing {before} -> {Value} (raised)");
        }

        /// <summary>Sets standing directly (debug, tests). Still respects the floor.</summary>
        public static void Set(int value)
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc == null)
                return;
            int target = Mathf.Clamp(value, Tuning.standingFloor, 100);
            pmc.RelationWith(Faction.OfPlayer).baseGoodwill = target;
            Faction.OfPlayer.RelationWith(pmc).baseGoodwill = target;
        }
    }
}
