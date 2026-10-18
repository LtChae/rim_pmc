using RimWorld;

namespace PMC
{
    /// <summary>Pulls the player's goodwill with the company to its maximum while the colony is under contract.</summary>
    public class GoodwillSituationWorker_UnderContract : GoodwillSituationWorker
    {
        public override int GetNaturalGoodwillOffset(Faction other)
        {
            return PMCFaction.IsPMC(other) && ServiceContract.Signed ? 100 : 0;
        }
    }
}
