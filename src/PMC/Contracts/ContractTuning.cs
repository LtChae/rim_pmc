using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Tuning for one of our contract quest scripts, as a mod extension on its QuestScriptDef.
    /// Each contract reads only the fields it uses. All numbers are placeholders until playtesting.
    /// </summary>
    public class ContractTuning : DefModExtension
    {
        // Payout: a pool of Performance split among the members who take part.
        /// <summary>Pool = vanilla's favor for the reward value x this factor.</summary>
        public float performancePoolFactor = 2f;
        public IntRange performancePool = new IntRange(2, 40);

        /// <summary>Standing lost when the contract fails after acceptance.</summary>
        public int failPenalty = 8;

        /// <summary>Raid points = threat points x this.</summary>
        public FloatRange pointsFactor = new FloatRange(1f, 1f);

        // Defend the FOB
        public FloatRange warningDays = new FloatRange(1f, 2.5f);
        public IntRange waves = new IntRange(1, 3);
        public float waveGapHours = 3.6f;

        // Hold Position
        public IntRange siteDistance = new IntRange(2, 8);
        public float reachDays = 6f;
        public FloatRange holdDays = new FloatRange(1.5f, 2.5f);
        public FloatRange firstRaidHours = new FloatRange(2f, 4f);
        public FloatRange raidIntervalHours = new FloatRange(10f, 16f);

        public static ContractTuning For(QuestScriptDef def) => def?.GetModExtension<ContractTuning>() ?? new ContractTuning();

        /// <summary>The tuning of the script whose root is this node (QuestGen.Root is not set during test runs).</summary>
        public static ContractTuning ForRoot(QuestNode root) =>
            For(QuestGen.Root?.root == root ? QuestGen.Root : DefDatabase<QuestScriptDef>.AllDefsListForReading.FirstOrDefault(d => d.root == root));
    }
}
