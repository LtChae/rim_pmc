using System.Collections.Generic;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Defend the FOB: HQ intel warns of an attack on the home base. After a warning period, one or more waves
    /// arrive. Defeating every wave pays the members on the base. Losing the base fails the contract.
    /// Slate in: asker, points; map (optional).
    /// </summary>
    public class QuestNode_Root_PMCDefendFOB : QuestNode
    {
        protected override bool TestRunInt(Slate slate) =>
            PMCFaction.Faction != null && (slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap) != null && ContractGen.TryFindEnemy(out _);

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);

            Map map = slate.Get<Map>("map") ?? QuestGen_Get.GetMap();
            slate.Set("map", map);
            float points = slate.Get("points", 0f) * tuning.pointsFactor.RandomInRange;
            slate.Set("points", points);
            QuestScriptDefOf.Util_GetDefaultRewardValueFromPoints.Run();
            ContractGen.TryFindEnemy(out Faction enemy);
            slate.Set("enemyFaction", enemy);

            // Bad intel: every wave is heavier than briefed, and the first one tells the player so.
            bool badIntel = ContractGen.RollBadIntel(tuning, out float factor);
            float wavePoints = points * factor;

            int waves = tuning.waves.RandomInRange;
            // An Intelligence estimate spots the attack earlier.
            int firstDelay = (int)((tuning.warningDays.RandomInRange + PlanManager.FobWarningDaysOffset()) * GenDate.TicksPerDay);
            int gap = (int)(tuning.waveGapHours * GenDate.TicksPerHour);
            var defeated = new List<string>();
            for (int i = 0; i < waves; i++)
            {
                string tag = "wave" + i;
                bool first = i == 0;
                quest.Delay(firstDelay + i * gap, () =>
                    {
                        quest.Raid(map.Parent, wavePoints, enemy, tag: tag);
                        if (first && badIntel)
                            ContractGen.AddBadIntelLetter(quest, "PMC_BadIntelFOB", lookTargets: new object[] { map.Parent });
                    },
                    expiryInfoPart: first ? "PMC_FOBAttackIn".Translate().ToString() : null,
                    expiryInfoPartTip: first ? "PMC_FOBAttackOn".Translate().ToString() : null);
                // The raid's lord carries this tag and sends AllEnemiesDefeated under it.
                defeated.Add(QuestGenUtility.QuestTagSignal(QuestGenUtility.HardcodedTargetQuestTagWithQuestID(tag), "AllEnemiesDefeated"));
            }

            string held = QuestGenUtility.HardcodedSignalWithQuestID("fobHeld");
            quest.SignalPassAll(null, defeated, held);
            ContractGen.AddPayout(quest, map.Parent, held, ContractGen.PerformancePool(tuning));
            quest.End(QuestEndOutcome.Success, inSignal: held, sendStandardLetter: true);

            ContractGen.FailOn(quest, QuestGenUtility.HardcodedSignalWithQuestID("map.MapRemoved"), tuning);

            slate.Set("waveCount", waves);
            slate.Set("warningDays", (firstDelay / (float)GenDate.TicksPerDay).ToString("0.#"));
        }
    }
}
