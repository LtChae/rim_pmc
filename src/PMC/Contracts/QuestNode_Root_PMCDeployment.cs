using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Deployment: HQ borrows part of the unit for some days. A company shuttle collects the members (only members
    /// may board, see Patch_CompShuttle_IsAllowed), and they come back by drop pod when the deployment ends. The
    /// returning members share the pay. Built from vanilla's pickup subscript and lend part, which work with any
    /// faction; vanilla's PawnLend counts followers and pays the accepter, so we don't use it.
    /// Slate in: asker; map (optional).
    /// </summary>
    public class QuestNode_Root_PMCDeployment : QuestNode
    {
        public const string ShuttleTag = "PMCDeployment";

        private static QuestScriptDef PickupScript => DefDatabase<QuestScriptDef>.GetNamedSilentFail("Util_TransportShip_Pickup");

        /// <summary>Members on the map who could board: free, healthy, adult.</summary>
        public static List<Pawn> Available(Map map)
        {
            if (map == null)
                return new List<Pawn>();
            return map.mapPawns.FreeColonistsSpawned
                .Where(p => Membership.IsMember(p) && p.ageTracker.Adult && !p.Downed && !p.InMentalState
                    && p.health.capacities.CanBeAwake && p.health.capacities.CapableOf(PawnCapacityDefOf.Moving)
                    && p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
                .ToList();
        }

        public static bool IsDeploymentShuttle(Thing shuttle) =>
            shuttle?.questTags != null && shuttle.questTags.Any(t => t.EndsWith("." + ShuttleTag));

        protected override bool TestRunInt(Slate slate)
        {
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return PMCFaction.Faction != null && ModsConfig.RoyaltyActive && PickupScript != null
                && Available(map).Count >= tuning.minMembersOnBase;
        }

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Faction pmc = PMCFaction.Faction;

            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            slate.Set("map", map);
            int available = Available(map).Count;
            int count = Mathf.Clamp(GenMath.RoundRandom(available * tuning.deployFraction.RandomInRange), 1, Mathf.Max(1, available - 1));
            int days = tuning.deployDays.RandomInRange;
            slate.Set("rewardValue", tuning.rewardValueClamp.ClampToRange(count * days * tuning.rewardValuePerMemberDay));

            // The company shuttle, via vanilla's pickup subscript (it reads these from the slate).
            slate.Set("requireColonistCount", count);
            slate.Set("acceptColonists", true);
            slate.Set("acceptChildren", false);
            slate.Set("onlyAcceptColonists", true);
            slate.Set("onlyAcceptHealthy", true);
            slate.Set("leaveDelayTicks", GenDate.TicksPerDay);
            slate.Set("leaveImmediatelyWhenSatisfied", true);
            quest.Delay(3500, () => PickupScript.Run());
            Thing shuttle = slate.Get<Thing>("pickupShipThing");
            QuestUtility.AddQuestTag(ref shuttle.questTags, QuestGenUtility.HardcodedTargetQuestTagWithQuestID(ShuttleTag));

            string sent = QuestGenUtility.HardcodedSignalWithQuestID("pickupShipThing.SentSatisfied");
            string returned = QuestGenUtility.HardcodedSignalWithQuestID("deploymentReturned");
            string allDied = QuestGenUtility.HardcodedSignalWithQuestID("deploymentDied");
            var lend = new QuestPart_LendColonistsToFaction
            {
                inSignalEnable = sent,
                shuttle = shuttle,
                lendColonistsToFaction = pmc,
                returnLentColonistsInTicks = days * GenDate.TicksPerDay,
                returnMap = map.Parent,
                outSignalColonistsDied = allDied
            };
            lend.outSignalsCompleted.Add(returned);
            quest.AddPart(lend);
            quest.TendPawnsWithMedicine(ThingDefOf.MedicineIndustrial, allowSelfTend: true, null, shuttle, sent);

            ContractGen.AddPayout(quest, null, returned, ContractGen.PerformancePool(tuning), payLentPawns: true);
            quest.End(QuestEndOutcome.Success, inSignal: returned, sendStandardLetter: true);
            // Losing everyone on deployment is HQ's loss as much as the unit's: no penalty, no pay.
            quest.End(QuestEndOutcome.Unknown, inSignal: allDied, sendStandardLetter: true);
            ContractGen.FailOn(quest, QuestGenUtility.HardcodedSignalWithQuestID("pickupShipThing.Destroyed"), tuning);
            ContractGen.FailOn(quest, QuestGenUtility.HardcodedSignalWithQuestID("pickupShipThing.LeftBehind"), tuning);

            slate.Set("deployCount", count);
            slate.Set("deployDays", days);
        }
    }
}
