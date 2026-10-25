using RimWorld;
using Verse;
using Verse.AI.Group;

namespace PMC
{
    /// <summary>Makes the board visitor's lord once the shuttle lands. The lord waits near the unit colors.</summary>
    public class QuestPart_PMCBoardLord : QuestPart_MakeLord
    {
        public Pawn visitor;
        public Thing shuttle;
        public string questTag;
        public int waitTicks;

        public override bool QuestPartReserves(Pawn p) => p == visitor;

        protected override Lord MakeLord()
        {
            Map map = Map;
            Thing colors = map.listerThings.ThingsOfDef(PMC_DefOf.PMC_Flagpole).Find(t => t.Faction != null && t.Faction.IsPlayer && CompUnitColors.Usable(t));
            IntVec3 center = colors?.Position ?? shuttle?.PositionHeld ?? map.Center;
            if (!CellFinder.TryFindRandomCellNear(center, map, 4, c => c.Standable(map) && !c.Fogged(map), out IntVec3 spot))
                spot = center;
            Lord lord = LordMaker.MakeNewLord(faction, new LordJob_PMCBoardVisit(visitor, shuttle, spot, waitTicks), map);
            QuestUtility.AddQuestTag(ref lord.questTags, questTag);
            return lord;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref visitor, "visitor");
            Scribe_References.Look(ref shuttle, "shuttle");
            Scribe_Values.Look(ref questTag, "questTag");
            Scribe_Values.Look(ref waitTicks, "waitTicks");
        }
    }
}
