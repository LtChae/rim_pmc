using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>Signs the colony on with the company when the signal arrives (HQ's offer accepted).</summary>
    public class QuestPart_PMCSignContract : QuestPart
    {
        public string inSignal;
        public MapParent mapParent;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag != inSignal)
                return;
            Map map = mapParent != null && mapParent.HasMap ? mapParent.Map : Find.AnyPlayerHomeMap;
            ServiceContract.Sign(map, sendFoundingOfficer: true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_References.Look(ref mapParent, "mapParent");
        }
    }
}
