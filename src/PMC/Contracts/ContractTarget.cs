using System;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The rival company a contract is aimed at, set only while HQ generates one. When rivals exist, most contracts
    /// target them (ContractPoolDef.rivalTargetChance): our own roots read <see cref="Rival"/> through
    /// ContractGen.TryFindEnemy, Patrol hands it to its threat sites, and vanilla site scripts get it from the
    /// SiteMakerHelper.TryFindRandomFactionFor postfix. Outside generation it is null, so vanilla's own quests are
    /// never touched.
    /// </summary>
    public static class ContractTarget
    {
        /// <summary>The rival this contract targets, or null for "any hostile faction".</summary>
        public static Faction Rival { get; private set; }

        /// <summary>Rolls whether the contract being generated targets a rival, until the scope is disposed.</summary>
        public static IDisposable Roll()
        {
            Faction rival = null;
            if (Rand.Chance(Contracts.Pool.rivalTargetChance))
                PMCFaction.All.Where(IsTargetable).TryRandomElement(out rival);
            return new Scope(rival);
        }

        /// <summary>Forces the contract being generated against <paramref name="rival"/> (debug, self-test).</summary>
        public static IDisposable Force(Faction rival) => new Scope(IsTargetable(rival) ? rival : null);

        /// <summary>A rival company hostile to the colony that can field a fight.</summary>
        public static bool IsTargetable(Faction faction) =>
            PMCFaction.IsRival(faction) && !faction.defeated && faction.HostileTo(Faction.OfPlayer);

        private sealed class Scope : IDisposable
        {
            private readonly Faction previous;

            public Scope(Faction rival)
            {
                previous = Rival;
                Rival = rival;
            }

            public void Dispose() => Rival = previous;
        }
    }
}
