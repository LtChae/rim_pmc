using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>Stops a site's recurring raids (the position has been held and handed over).</summary>
    public class QuestPart_PMCStopSiteRaids : QuestPart
    {
        public string inSignal;
        public WorldObject site;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag == inSignal)
                site?.GetComponent<TimedDetectionRaids>()?.ResetCountdown();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_References.Look(ref site, "site");
        }
    }
}
