using System;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The enemy a contract is aimed at, set only while HQ generates one. Most contracts target an enemy chosen
    /// here (ContractPoolDef.rivalTargetChance): the current campaign's target while a campaign is on, otherwise a
    /// rival company. Our own roots read <see cref="Target"/> through ContractGen.TryFindEnemy, Patrol hands it to its
    /// threat sites, and vanilla site scripts get it from the SiteMakerHelper.TryFindRandomFactionFor postfix.
    /// Outside generation it is null, so vanilla's own quests are never touched.
    /// </summary>
    public static class ContractTarget
    {
        /// <summary>The faction this contract targets, or null for "any hostile faction".</summary>
        public static Faction Target { get; private set; }

        /// <summary>Rolls whether the contract being generated targets a chosen enemy, until the scope is disposed.</summary>
        public static IDisposable Roll()
        {
            Faction target = null;
            if (Rand.Chance(Contracts.Pool.rivalTargetChance))
            {
                Faction campaign = CampaignManager.Current?.Target;
                if (CanForce(campaign))
                    target = campaign;
                else
                    PMCFaction.All.Where(IsTargetable).TryRandomElement(out target);
            }
            return new Scope(target);
        }

        /// <summary>Forces the contract being generated against <paramref name="enemy"/> (campaign missions, debug, self-test).</summary>
        public static IDisposable Force(Faction enemy) => new Scope(CanForce(enemy) ? enemy : null);

        /// <summary>A rival company hostile to the colony that can field a fight.</summary>
        public static bool IsTargetable(Faction faction) =>
            PMCFaction.IsRival(faction) && !faction.defeated && faction.HostileTo(Faction.OfPlayer);

        /// <summary>Any faction a contract may be aimed at: hostile to the colony, not the employer, not defeated.</summary>
        public static bool CanForce(Faction faction) =>
            faction != null && !faction.IsPlayer && !faction.defeated && !PMCFaction.IsEmployer(faction) && faction.HostileTo(Faction.OfPlayer);

        private sealed class Scope : IDisposable
        {
            private readonly Faction previous;

            public Scope(Faction target)
            {
                previous = Target;
                Target = target;
            }

            public void Dispose() => Target = previous;
        }
    }
}
