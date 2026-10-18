using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>The redeployment's transport question. Stays in the stack until answered or the order ends.</summary>
    public class ChoiceLetter_PMCRedeployTransport : ChoiceLetter
    {
        private QuestPart_PMCRedeployChoice Part => QuestPart_PMCRedeployChoice.Of(quest);

        public override bool CanDismissWithRightClick => false;

        public override bool CanShowInLetterStack => base.CanShowInLetterStack && Part != null && Part.Open;

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (Part == null || !Part.Open)
                {
                    yield return Option_Close;
                    yield break;
                }
                yield return Choose("PMC_RedeployChoiceShuttles", QuestPart_PMCRedeployChoice.Transport.Shuttles);
                yield return Choose("PMC_RedeployChoiceOwn", QuestPart_PMCRedeployChoice.Transport.Own);
                yield return Option_Postpone;
                if (quest != null && !quest.hidden)
                    yield return Option_ViewInQuestsTab(postpone: true);
            }
        }

        private DiaOption Choose(string key, QuestPart_PMCRedeployChoice.Transport transport) => new DiaOption(key.Translate())
        {
            action = () =>
            {
                Part?.Choose(transport);
                Find.LetterStack.RemoveLetter(this);
            },
            resolveTree = true
        };
    }
}
