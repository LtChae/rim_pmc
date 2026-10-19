using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>A quest script HQ may offer as a contract.</summary>
    public class ContractEntry
    {
        public QuestScriptDef quest;
        public float weight = 1f;

        /// <summary>Only offered once the unit has at least this many members.</summary>
        public int minMembers = 1;
    }

    /// <summary>
    /// Contracts HQ offers on a schedule. Each is a quest script that takes an "asker"; the company's leader is
    /// preset as the asker, so the quest comes from the PMC and its honor rewards pay Performance.
    /// </summary>
    public class ContractPoolDef : Def
    {
        public FloatRange intervalDays = new FloatRange(4f, 7f);
        public float firstOfferDays = 1.5f;
        /// <summary>While a rival company exists, the chance a contract is aimed at one rather than any hostile faction.</summary>
        public float rivalTargetChance = 0.75f;
        public List<ContractEntry> contracts = new List<ContractEntry>();

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            foreach (ContractEntry entry in contracts)
            {
                if (entry.quest == null)
                    yield return "contract entry with no quest";
            }
        }
    }
}
