using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;

namespace PMC
{
    /// <summary>
    /// The employer pays in scrip: each reward option's items become scrip of the same value. Patched where vanilla
    /// settles one option's rewards, after its own repeat checks and before the descriptions and delivery parts are
    /// made, so the quest text, the reward card and the drop pods all carry scrip. A second scrip-only option is
    /// then a repeat, which vanilla drops: contracts end up offering scrip or goodwill.
    /// </summary>
    [HarmonyPatch(typeof(QuestGen_Rewards), "TryGenerateNonRepeatingRewards")]
    public static class Patch_QuestGenRewards_Scrip
    {
        public static void Postfix(RewardsGeneratorParams parms, List<Reward> __result)
        {
            if (PMCFaction.IsEmployer(parms.giverFaction))
                Scrip.Convert(__result);
        }
    }
}
