using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Once the order is accepted, asks how the unit will travel: company shuttles (sends the shuttles signal) or
    /// its own transport (nothing more from HQ). The choice is made from a letter that stays until answered.
    /// </summary>
    public class QuestPart_PMCRedeployChoice : QuestPart
    {
        public enum Transport { Undecided, Shuttles, Own }

        public string inSignal;
        public string shuttlesSignal;
        public Transport chosen = Transport.Undecided;

        public static QuestPart_PMCRedeployChoice Of(Quest quest) =>
            quest?.PartsListForReading.OfType<QuestPart_PMCRedeployChoice>().FirstOrDefault();

        public bool Open => chosen == Transport.Undecided && quest != null && quest.State == QuestState.Ongoing;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag != inSignal || chosen != Transport.Undecided)
                return;
            ChoiceLetter letter = LetterMaker.MakeLetter("PMC_RedeployChoiceLabel".Translate(), "PMC_RedeployChoiceText".Translate(),
                PMC_DefOf.PMC_RedeployTransportChoice, PMCFaction.Faction, quest);
            letter.title = quest.name;
            Find.LetterStack.ReceiveLetter(letter);
        }

        public void Choose(Transport transport)
        {
            if (!Open || transport == Transport.Undecided)
                return;
            chosen = transport;
            if (transport == Transport.Shuttles)
                Find.SignalManager.SendSignal(new Signal(shuttlesSignal));
            else
                Messages.Message("PMC_RedeployOwnTransport".Translate(), MessageTypeDefOf.NeutralEvent);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_Values.Look(ref shuttlesSignal, "shuttlesSignal");
            Scribe_Values.Look(ref chosen, "chosen", Transport.Undecided);
        }
    }
}
