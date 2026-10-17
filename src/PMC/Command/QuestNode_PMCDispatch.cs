using System.Collections.Generic;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>Quest node: makes generated pawns HQ personnel of the given rank, so they keep it when they join.</summary>
    public class QuestNode_PMCDispatch : QuestNode
    {
        [NoTranslate]
        public SlateRef<IEnumerable<Pawn>> pawns;

        public SlateRef<RoyalTitleDef> rank;

        /// <summary>Cap on Shooting and Melee; -1 for none.</summary>
        public SlateRef<int> maxCombatSkill = -1;

        protected override bool TestRunInt(Slate slate) => PMCFaction.Faction != null;

        protected override void RunInt()
        {
            Slate slate = QuestGen.slate;
            IEnumerable<Pawn> list = pawns.GetValue(slate);
            RoyalTitleDef title = rank.GetValue(slate);
            if (list == null || title == null)
                return;
            int cap = maxCombatSkill.GetValue(slate);
            foreach (Pawn pawn in list)
                Dispatch.Prepare(pawn, title, cap);
        }
    }
}
