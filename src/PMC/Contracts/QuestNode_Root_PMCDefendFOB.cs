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

            // Shared setup; it also sets "operation", which the campaign's counterattack names itself with.
            float points = CampaignMissions.Begin(tuning, out Map map, out Faction enemy);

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
                // The raid can arrive in several groups; the wave is defeated once all of them are gone.
                defeated.Add(QuestPart_PMCWaveDefeated.Add(quest, tag));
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
