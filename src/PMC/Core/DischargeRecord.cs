using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>What an honorably discharged pawn left behind, so re-enlisting can reinstate it.</summary>
    public class DischargeRecord : IExposable
    {
        public RoyalTitleDef rank;
        public int performance;

        public DischargeRecord()
        {
        }

        public DischargeRecord(RoyalTitleDef rank, int performance)
        {
            this.rank = rank;
            this.performance = performance;
        }

        public void ExposeData()
        {
            Scribe_Defs.Look(ref rank, "rank");
            Scribe_Values.Look(ref performance, "performance");
        }
    }
}
