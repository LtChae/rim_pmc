using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Starts the colony as a PMC unit under contract with a random company on the planet: the most sociable
    /// colonist is commissioned, everyone else enlists, the starting kit (worn, carried and loose) counts as issued,
    /// and the unit colors and a supply beacon are set up near the landing site.
    /// </summary>
    public class ScenPart_PMCUnit : ScenPart
    {
        /// <summary>The field unit starts trained but not sharp.</summary>
        public const float StartingDrill = 0.5f;

        public override string Summary(Scenario scen) => "PMC_ScenPart_UnitSummary".Translate();

        public override void PostGameStart()
        {
            Map map = Find.AnyPlayerHomeMap;
            if (map == null || PMCFaction.Faction == null)
            {
                Log.Error("[PMC] scenario start: no home map or no company faction");
                return;
            }

            // The unit serves a random company on the planet; the others become its enemies. A colony already under
            // contract (the self-test calls this again) keeps its employer.
            List<Faction> enemies = null;
            if (!ServiceContract.Signed)
            {
                Faction employer = PMCFaction.All.RandomElement();
                ServiceContract.Sign(map, employer, sendFoundingOfficer: false);
                enemies = RivalRelations.EnemiesOf(employer).Where(PMCFaction.IsPMC).ToList();
            }
            Faction company = PMCFaction.Faction;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.Where(p => p.royalty != null).ToList();
            Pawn officer = colonists
                .Where(p => Membership.CanEnlist(p).Accepted)
                .OrderByDescending(p => p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0)
                .FirstOrDefault();
            if (officer != null)
                MembershipActions.SetRank(officer, PMC_DefOf.PMC_SecondLieutenant);
            foreach (Pawn pawn in colonists)
            {
                if (pawn != officer && Membership.CanEnlist(pawn).Accepted)
                    MembershipActions.Enlist(pawn);
            }
            foreach (Pawn pawn in colonists)
                DrillRules.SetLevel(pawn, StartingDrill);

            MarkStartingKitIssued(map, colonists);
            IntVec3 center = colonists.Count > 0 ? colonists[0].Position : map.Center;
            SpawnNear(PMC_DefOf.PMC_Flagpole, center, map);
            SpawnNear(PMC_DefOf.PMC_SupplyBeacon, center, map);

            // Sent after the start dialog, so it sits in the letter stack as the unit's standing orders.
            string text = "PMC_ScenarioEmployerText".Translate(company.Named("FACTION")) + "\n\n" + "PMC_WelcomeText".Translate();
            if (!enemies.NullOrEmpty())
                text += "\n\n" + RivalRelations.EnemiesText(company, enemies);
            Find.LetterStack.ReceiveLetter("PMC_WelcomeLabel".Translate(), text, LetterDefOf.NeutralEvent, officer, company);
        }

        private static void MarkStartingKitIssued(Map map, List<Pawn> colonists)
        {
            var supplied = new HashSet<ThingDef>(Entitlement.Lines.Select(l => l.thing));
            foreach (Thing thing in map.listerThings.AllThings.ToList())
            {
                if (supplied.Contains(thing.def))
                {
                    CompIssued.MarkIssued(thing);
                    SupplyDrops.DyeUniform(thing);
                }
            }
            foreach (Pawn pawn in colonists)
            {
                if (!Membership.IsMember(pawn))
                    continue;
                pawn.apparel?.WornApparel.ForEach(a =>
                {
                    CompIssued.MarkIssued(a);
                    if (supplied.Contains(a.def))
                        SupplyDrops.DyeUniform(a);
                });
                pawn.equipment?.AllEquipmentListForReading.ForEach(e => CompIssued.MarkIssued(e));
            }
        }

        private static void SpawnNear(ThingDef def, IntVec3 center, Map map)
        {
            bool Valid(IntVec3 c) => c.Standable(map) && c.GetFirstBuilding(map) == null && !c.Roofed(map) && c.GetFirstItem(map) == null;
            if (!CellFinder.TryFindRandomCellNear(center, map, 8, Valid, out IntVec3 cell))
                return;
            Thing building = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            building.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(building, cell, map);
        }
    }
}
