using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Costs the unit standing when the signal arrives (a failed contract, say).</summary>
    public class QuestPart_PMCStandingPenalty : QuestPart
    {
        public string inSignal;
        public int amount;
        public string reasonKey;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag == inSignal)
                Standing.Penalize(amount, reasonKey);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_Values.Look(ref amount, "amount");
            Scribe_Values.Look(ref reasonKey, "reasonKey");
        }
    }
}
