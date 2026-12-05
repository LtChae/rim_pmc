using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// Relations between companies, and between the colony and its employer's enemies. Every company is hostile to
    /// every other from the moment it exists. Signing makes the employer's enemies the colony's enemies; rival
    /// companies then stay enemies for as long as the contract lasts (GoodwillSituationWorker_RivalCompany caps the
    /// colony's goodwill with them, and the sweep repairs anything that slipped through). Other inherited enemies
    /// only start hostile and follow vanilla diplomacy after that.
    /// </summary>
    public static class RivalRelations
    {
        public const int RivalGoodwill = -100;

        /// <summary>The goodwill an inherited, non-company enemy starts at (or lower, if it already was).</summary>
        public const int InheritedGoodwill = -75;

        /// <summary>Makes every pair of companies on the planet hostile. Run on new games and loads.</summary>
        public static void EnforceBetweenCompanies()
        {
            List<Faction> companies = PMCFaction.All.ToList();
            for (int i = 0; i < companies.Count; i++)
            {
                for (int j = i + 1; j < companies.Count; j++)
                    SetHostile(companies[i], companies[j], RivalGoodwill, canSendLetter: false);
            }
        }

        /// <summary>
        /// On signing: every faction hostile to the employer becomes hostile to the colony. Returns the factions that
        /// weren't hostile to the colony before.
        /// </summary>
        public static List<Faction> InheritEnemies(Faction employer)
        {
            Faction player = Faction.OfPlayer;
            List<Faction> enemies = EnemiesOf(employer).ToList();
            List<Faction> added = enemies.Where(f => !f.HostileTo(player)).ToList();
            foreach (Faction faction in enemies)
                SetHostile(player, faction, PMCFaction.IsPMC(faction) ? RivalGoodwill : InheritedGoodwill, canSendLetter: false);
            Find.GoodwillSituationManager?.RecalculateAll(canSendHostilityChangedLetter: false);
            return added;
        }

        /// <summary>The factions a colony signing with <paramref name="employer"/> would take on as enemies.</summary>
        public static IEnumerable<Faction> EnemiesOf(Faction employer)
        {
            foreach (Faction faction in Find.FactionManager.AllFactionsListForReading)
            {
                if (faction == employer || faction.IsPlayer || faction.Hidden || faction.defeated || faction.temporary)
                    continue;
                if (PMCFaction.IsPMC(faction) || faction.HostileTo(employer))
                    yield return faction;
            }
        }

        /// <summary>While under contract, every rival company stays hostile to the colony. Called from the sweep.</summary>
        public static void EnforceLocked()
        {
            if (!ServiceContract.Signed)
                return;
            Faction player = Faction.OfPlayer;
            foreach (Faction rival in PMCFaction.All)
            {
                if (PMCFaction.IsRival(rival) && (!rival.HostileTo(player) || rival.BaseGoodwillWith(player) > RivalGoodwill))
                    SetHostile(player, rival, RivalGoodwill, canSendLetter: true);
            }
        }

        /// <summary>
        /// Saves from when the Empire was every company's permanent enemy: companies become neutral to it, and a signed
        /// colony drops the hostility it inherited. Runs once per save, so a later falling-out with the Empire stands.
        /// </summary>
        public static void RepairEmpireRelations()
        {
            Faction empire = Faction.OfEmpire;
            if (empire == null)
                return;
            foreach (Faction company in PMCFaction.All)
                SetNeutral(company, empire);
            if (ServiceContract.Signed)
                SetNeutral(Faction.OfPlayer, empire);
            Find.GoodwillSituationManager?.RecalculateAll(canSendHostilityChangedLetter: false);
        }

        /// <summary>Ends a hostility in both directions, at goodwill 0. Does nothing if the two aren't hostile.</summary>
        private static void SetNeutral(Faction a, Faction b)
        {
            FactionRelation there = a.RelationWith(b, allowNull: true);
            FactionRelation back = b.RelationWith(a, allowNull: true);
            if (there == null || back == null || there.kind != FactionRelationKind.Hostile)
                return;
            there.baseGoodwill = back.baseGoodwill = 0;
            there.kind = back.kind = FactionRelationKind.Neutral;
            a.Notify_RelationKindChanged(b, FactionRelationKind.Hostile, false, null, GlobalTargetInfo.Invalid, out _);
            b.Notify_RelationKindChanged(a, FactionRelationKind.Hostile, false, null, GlobalTargetInfo.Invalid, out _);
            PMCMod.Debug($"{a.Name} and {b.Name} are now neutral");
        }

        /// <summary>The paragraph telling the player who their new enemies are.</summary>
        public static string EnemiesText(Faction employer, List<Faction> enemies)
        {
            string list = enemies.Select(f => "  - " + f.Name).ToLineList();
            return "PMC_InheritedEnemiesText".Translate(employer.Named("FACTION"), list.Named("LIST"));
        }

        /// <summary>
        /// Sets both directions hostile, at <paramref name="goodwill"/> or lower. Uses vanilla's change notification,
        /// so lords and visitors on the map turn hostile as they would after a goodwill drop.
        /// </summary>
        public static void SetHostile(Faction a, Faction b, int goodwill, bool canSendLetter)
        {
            if (a == null || b == null || a == b)
                return;
            FactionRelation there = a.RelationWith(b, allowNull: true);
            FactionRelation back = b.RelationWith(a, allowNull: true);
            if (there == null || back == null)
            {
                a.TryMakeInitialRelationsWith(b);
                there = a.RelationWith(b, allowNull: true);
                back = b.RelationWith(a, allowNull: true);
                if (there == null || back == null)
                    return;
            }
            FactionRelationKind previous = there.kind;
            there.baseGoodwill = System.Math.Min(there.baseGoodwill, goodwill);
            back.baseGoodwill = System.Math.Min(back.baseGoodwill, goodwill);
            there.kind = back.kind = FactionRelationKind.Hostile;
            // During world generation there is nothing to notify, and the player faction may not exist yet.
            if (previous == FactionRelationKind.Hostile || Current.ProgramState != ProgramState.Playing)
                return;
            a.Notify_RelationKindChanged(b, previous, canSendLetter, null, GlobalTargetInfo.Invalid, out _);
            b.Notify_RelationKindChanged(a, previous, canSendLetter, null, GlobalTargetInfo.Invalid, out _);
        }
    }

    /// <summary>Companies are created hostile to each other, in new worlds and when one is added later.</summary>
    [HarmonyPatch(typeof(Faction), nameof(Faction.TryMakeInitialRelationsWith))]
    public static class Patch_Faction_TryMakeInitialRelationsWith
    {
        public static void Postfix(Faction __instance, Faction other)
        {
            if (__instance != other && PMCFaction.IsPMC(__instance) && PMCFaction.IsPMC(other))
                RivalRelations.SetHostile(__instance, other, RivalRelations.RivalGoodwill, canSendLetter: false);
        }
    }
}
