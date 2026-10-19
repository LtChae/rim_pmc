using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Quest node: packs the unit colors, minified, into a delivery's cargo list, so a newly signed unit can start
    /// enlisting and drawing supply (drops come down at the colors without a vanilla beacon) once the founding officer lands.
    /// Runs after the join node, so only the pawns on the list join the colony.
    /// </summary>
    public class QuestNode_PMCFoundingKit : QuestNode
    {
        [NoTranslate]
        public SlateRef<string> addToList;

        protected override bool TestRunInt(Slate slate) => true;

        protected override void RunInt()
        {
            Slate slate = QuestGen.slate;
            string list = addToList.GetValue(slate);
            ThingDef def = PMC_DefOf.PMC_Flagpole;
            Thing colors = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            QuestGenUtility.AddToOrMakeList(slate, list, colors.MakeMinified());
        }
    }
}
