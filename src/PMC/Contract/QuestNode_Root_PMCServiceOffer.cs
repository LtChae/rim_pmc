using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// A company's one-off offer to an unsigned colony: accept and the colony signs on with the asker's company,
    /// and HQ flies in a founding officer with the unit colors and a supply beacon. Ignoring it costs nothing; the
    /// comms console still works later.
    /// Slate in: asker; map (optional).
    /// </summary>
    public class QuestNode_Root_PMCServiceOffer : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return map != null && ServiceContract.CanSign(slate.Get<Pawn>("asker")?.Faction).Accepted;
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            slate.Set("map", map);
            Faction company = slate.Get<Pawn>("asker").Faction;
            slate.Set("pmcFaction", company);

            string accepted = slate.Get<string>("inSignal");
            quest.AddPart(new QuestPart_PMCSignContract { inSignal = accepted, mapParent = map.Parent, company = company });
            quest.End(QuestEndOutcome.Success, inSignal: accepted);
        }
    }
}
