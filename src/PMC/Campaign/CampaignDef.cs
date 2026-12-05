using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Campaign tuning (PMC_Campaign). A campaign is a track of stages, each unlocked by spending analyzed Intel and
    /// won by completing its mission. All numbers are placeholders until playtesting.
    /// </summary>
    public class CampaignDef : Def
    {
        // ---- the track ----
        /// <summary>
        /// Intel cost of each stage of the longest track, first to last (middleStageCount.max + 2 entries). A shorter
        /// track takes the first costs in order and always ends on the last.
        /// </summary>
        public List<int> stageCosts = new List<int>();
        public QuestScriptDef firstMission;
        public QuestScriptDef lastMission;
        /// <summary>The middle stages are drawn from this pool without repeats when a campaign opens.</summary>
        public List<QuestScriptDef> middleMissions = new List<QuestScriptDef>();
        /// <summary>How many middle stages a campaign draws.</summary>
        public IntRange middleStageCount = new IntRange(1, 3);
        public RulePackDef operationNamer;

        // ---- timing ----
        public FloatRange firstCampaignDays = new FloatRange(10f, 15f);
        public FloatRange standDownDays = new FloatRange(2f, 3f);
        /// <summary>A lapsed mission offer comes back after this long, without spending more Intel.</summary>
        public float reofferDays = 3f;
        /// <summary>How often HQ checks the target is still a valid enemy, and looks for one while it has none.</summary>
        public float targetCheckDays = 1f;

        // ---- outcomes ----
        /// <summary>Share of a stage's cost refunded when its mission fails after acceptance (rounded down).</summary>
        public float failRefund = 0.5f;
        /// <summary>The FOB garrison grows by this factor after each failed assault.</summary>
        public float garrisonGrowth = 1.1f;
        /// <summary>Performance to every member on the roster when the campaign is won.</summary>
        public int campaignBonus = 5;
        public int winStanding = 10;

        // ---- Intel ----
        public float dropChance = 0.15f;
        public int carrierIntel = 1;
        public int leaderIntel = 3;
        public IntRange contractIntel = new IntRange(1, 2);
        public IntRange targetContractIntel = new IntRange(2, 4);
        public int captureIntel = 3;
        /// <summary>Work ticks per Intel item analyzed (15 in-game minutes).</summary>
        public int analyzeTicksPerItem = 625;

        // ---- Rotating Out ----
        public int campaignsToRotate = 3;
        public float rotationReofferDays = 30f;
        public QuestScriptDef rotationQuest;

        public int MinStageCount => middleStageCount.min + 2;

        public int MaxStageCount => middleStageCount.max + 2;

        /// <summary>The Intel costs of a track with this many stages.</summary>
        public List<int> CostsFor(int stageCount)
        {
            var costs = new List<int>();
            if (stageCosts.Count == 0 || stageCount <= 0)
                return costs;
            for (int i = 0; i < stageCount - 1; i++)
                costs.Add(stageCosts[System.Math.Min(i, stageCosts.Count - 2)]);
            costs.Add(stageCosts[stageCosts.Count - 1]);
            return costs;
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (stageCosts.Count < 2)
                yield return "a campaign needs at least two stages";
            if (middleStageCount.min < 0 || middleStageCount.max < middleStageCount.min)
                yield return "bad middleStageCount";
            if (stageCosts.Count != MaxStageCount)
                yield return $"stageCosts has {stageCosts.Count} entries, {MaxStageCount} needed (middleStageCount.max + 2)";
            if (middleMissions.Count < middleStageCount.max)
                yield return $"middleMissions has {middleMissions.Count} entries, {middleStageCount.max} needed";
            if (operationNamer == null)
                yield return "no operationNamer";
        }
    }

    /// <summary>Marks pawn kinds whose fighters always carry Intel when they fall (company NCOs and officers).</summary>
    public class IntelCarrierExtension : DefModExtension
    {
        public int count = 1;
    }
}
