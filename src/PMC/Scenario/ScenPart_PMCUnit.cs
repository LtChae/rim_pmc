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
            // Not just the spawned ones: in a real start the unit is still inside its drop pods (only quicktest drops
            // instantly), and everything here works on pawns and things held in the pods.
            List<Pawn> colonists = map.mapPawns.FreeColonists.Where(p => p.royalty != null).ToList();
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
            IntVec3 center = LandingSite(map, colonists);
            SpawnNear(PMC_DefOf.PMC_Flagpole, center, map);

            // Sent after the start dialog, so it sits in the letter stack as the unit's standing orders. A pawn still in
            // its pod is no use as a look target, so point at the landing site until it's out.
            string text = "PMC_ScenarioEmployerText".Translate(company.Named("FACTION")) + "\n\n" + "PMC_WelcomeText".Translate();
            if (!enemies.NullOrEmpty())
                text += "\n\n" + RivalRelations.EnemiesText(company, enemies);
            LookTargets look = officer != null && officer.Spawned ? new LookTargets(officer) : new LookTargets(center, map);
            Find.LetterStack.ReceiveLetter("PMC_WelcomeLabel".Translate(), text, LetterDefOf.NeutralEvent, look, company);
        }

        /// <summary>Where the unit came down: the map's player start spot, else wherever the first colonist is held.</summary>
        private static IntVec3 LandingSite(Map map, List<Pawn> colonists)
        {
            if (MapGenerator.PlayerStartSpotValid && MapGenerator.PlayerStartSpot.InBounds(map))
                return MapGenerator.PlayerStartSpot;
            foreach (Pawn pawn in colonists)
            {
                if (pawn.MapHeld == map)
                    return pawn.PositionHeld;
            }
            return map.Center;
        }

        private static void MarkStartingKitIssued(Map map, List<Pawn> colonists)
        {
            var supplied = new HashSet<ThingDef>(Entitlement.Lines.Select(l => l.thing));
            // Loose kit on the ground and in the drop pods alike. Not what pawns or corpses wear or carry: the
            // colonists' own gear is handled below, and nobody else's is issued.
            var things = new List<Thing>();
            ThingOwnerUtility.GetAllThingsRecursively(map, ThingRequest.ForGroup(ThingRequestGroup.HaulableEver), things,
                passCheck: holder => !(holder is Pawn) && !(holder is Corpse));
            foreach (Thing thing in things)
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
