using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// HQ's promotion board: a senior officer flies in with an escort, waits at the unit colors while the board
    /// sits, then flies out. Losing the visitor or the escort costs standing.
    /// </summary>
    public class QuestNode_Root_PMCPromotionBoard : QuestNode
    {
        public const string QuestTagName = "PMCPromotionBoard";

        protected override bool TestRunInt(Slate slate) => PMCFaction.Faction != null && slate.Get<Map>("map") != null;

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            Map map = slate.Get<Map>("map");
            Faction pmc = PMCFaction.Faction;
            CommandDef tuning = PMC_DefOf.PMC_Command;

            string tag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID(QuestTagName);
            string done = QuestGenUtility.QuestTagSignal(tag, LordJob_PMCBoardVisit.DoneSignal);
            string adjourned = QuestGenUtility.QuestTagSignal(tag, LordJob_PMCBoardVisit.AdjournedSignal);

            Thing shuttle = QuestGen_Shuttle.GenerateShuttle(pmc);
            Pawn visitor = quest.GeneratePawn(PMC_DefOf.PMC_Officer, pmc);
            MembershipActions.SetRank(visitor, PMC_DefOf.PMC_Colonel);
            var everyone = new List<Pawn> { visitor };
            var escorts = new List<Pawn>();
            for (int i = 0; i < tuning.boardEscortCount; i++)
            {
                Pawn escortPawn = quest.GeneratePawn(PMC_DefOf.PMC_Veteran, pmc);
                escorts.Add(escortPawn);
                everyone.Add(escortPawn);
            }
            quest.EnsureNotDowned(everyone);
            slate.Set("visitor", visitor);
            slate.Set("escorts", escorts);
            slate.Set("shuttle", shuttle);
            QuestUtility.AddQuestTag(ref shuttle.questTags, tag);
            QuestUtility.AddQuestTag(ref visitor.questTags, tag);

            shuttle.TryGetComp<CompShuttle>().requiredPawns = everyone;
            TransportShip ship = quest.GenerateTransportShip(TransportShipDefOf.Ship_Shuttle, everyone, shuttle).transportShip;
            slate.Set("boardShip", ship);
            QuestUtility.AddQuestTag(ref ship.questTags, tag);

            void Fly()
            {
                quest.AddShipJob_Arrive(ship, map.Parent, null, null, ShipJobStartMode.Instant, pmc);
                quest.AddShipJob(ship, ShipJobDefOf.Unload);
                quest.AddShipJob_WaitForever(ship, leaveImmediatelyWhenSatisfied: true, showGizmos: false, everyone.Cast<Thing>().ToList())
                    .sendAwayIfAnyDespawnedDownedOrDead = new List<Thing> { visitor };
            }
            int delay = (int)(tuning.boardArrivalDelayDays.RandomInRange * GenDate.TicksPerDay);
            if (delay > 0)
                quest.Delay(delay, Fly);
            else
                Fly();

            string landed = QuestGenUtility.HardcodedSignalWithQuestID("boardShip.Arrived");
            var board = new QuestPart_PMCBoardLord
            {
                inSignal = landed,
                faction = pmc,
                mapParent = map.Parent,
                visitor = visitor,
                shuttle = shuttle,
                questTag = tag,
                waitTicks = (int)(tuning.boardWaitDays * GenDate.TicksPerDay)
            };
            board.pawns.Add(visitor);
            quest.AddPart(board);
            var escort = new QuestPart_EscortPawn
            {
                inSignal = landed,
                escortee = visitor,
                faction = pmc,
                mapParent = map.Parent,
                shuttle = shuttle,
                questTag = tag,
                leavingDangerMessage = "PMC_BoardLeavingDanger".Translate()
            };
            escort.pawns.AddRange(escorts);
            quest.AddPart(escort);

            // Losses cost standing; the floor patch keeps the alliance.
            quest.FactionGoodwillChange(pmc, -tuning.penaltyVisitorLost, QuestGenUtility.HardcodedSignalWithQuestID("visitor.Killed"), historyEvent: HistoryEventDefOf.QuestPawnLost);
            quest.FactionGoodwillChange(pmc, -tuning.penaltyVisitorLost, QuestGenUtility.HardcodedSignalWithQuestID("visitor.Kidnapped"), historyEvent: HistoryEventDefOf.QuestPawnLost);
            quest.FactionGoodwillChange(pmc, -tuning.penaltyEscortLost, QuestGenUtility.HardcodedSignalWithQuestID("escorts.Killed"), historyEvent: HistoryEventDefOf.QuestPawnLost);

            foreach (string lost in new[] { "visitor.Killed", "visitor.Kidnapped", "visitor.LeftBehind", "visitor.Recruited", "shuttle.Killed" })
                quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.HardcodedSignalWithQuestID(lost), signalListenMode: QuestPart.SignalListenMode.OngoingOnly, sendStandardLetter: true);
            quest.Letter(LetterDefOf.NeutralEvent, adjourned, label: "PMC_BoardAdjournedLabel".Translate(), text: "PMC_BoardAdjournedText".Translate());
            quest.End(QuestEndOutcome.Unknown, inSignal: adjourned);
            quest.End(QuestEndOutcome.Success, inSignal: done, sendStandardLetter: true);

            slate.Set("delayDays", (delay / (float)GenDate.TicksPerDay).ToString("0.#"));
            slate.Set("waitDays", tuning.boardWaitDays.ToString("0.#"));
        }
    }
}
