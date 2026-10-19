using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>Signs the colony on with the offering company when the signal arrives (HQ's offer accepted).</summary>
    public class QuestPart_PMCSignContract : QuestPart
    {
        public string inSignal;
        public MapParent mapParent;
        public Faction company;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag != inSignal)
                return;
            Map map = mapParent != null && mapParent.HasMap ? mapParent.Map : Find.AnyPlayerHomeMap;
            // Offers made before rival companies didn't name one; there was only one company then.
            ServiceContract.Sign(map, company ?? PMCFaction.Faction, sendFoundingOfficer: true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_References.Look(ref mapParent, "mapParent");
            Scribe_References.Look(ref company, "company");
        }
    }
}
