using RimWorld;

namespace PMC
{
    /// <summary>Pulls the player's goodwill with the employer to its maximum while the colony is under contract.</summary>
    public class GoodwillSituationWorker_UnderContract : GoodwillSituationWorker
    {
        public override int GetNaturalGoodwillOffset(Faction other)
        {
            return PMCFaction.IsEmployer(other) ? 100 : 0;
        }
    }

    /// <summary>
    /// Locks rival companies as the colony's enemies while it is under contract: vanilla caps goodwill at the lowest
    /// situation maximum (Faction.GoodwillWith), so gifts, quests and drift can't buy peace with a rival.
    /// </summary>
    public class GoodwillSituationWorker_RivalCompany : GoodwillSituationWorker
    {
        public override int GetMaxGoodwill(Faction other)
        {
            return PMCFaction.IsRival(other) ? RivalRelations.RivalGoodwill : 100;
        }
    }
}
