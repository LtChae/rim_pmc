using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Rotating Out: after three won campaigns, HQ lifts the unit off the planet. Company shuttles land at the base
    /// and wait while the last enemy takes a parting shot. Lifting off with any member aboard ends the game with
    /// credits of our own. Declining, or the shuttles leaving with no member, costs nothing; HQ offers again later.
    /// </summary>
    public class QuestNode_Root_PMCRotatingOut : QuestNode
    {
        protected override bool TestRunInt(Slate slate) =>
            ModsConfig.RoyaltyActive && PMCFaction.Faction != null && (slate.Get<Map>("map") ?? Redeployment.HomeMap()) != null;

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest;
            Slate slate = QuestGen.slate;
            ContractTuning tuning = ContractTuning.ForRoot(this);
            Map map = slate.Get<Map>("map") ?? Redeployment.HomeMap();
            slate.Set("map", map);
            float points = slate.Get("points", 0f) * tuning.pointsFactor.RandomInRange;

            // The parting shot comes from the last campaign's enemy if it can still fight, else any enemy.
            Faction recent = CampaignManager.Current?.RecentTarget;
            Faction enemy;
            using (ContractTarget.Force(recent))
                ContractGen.TryFindEnemy(out enemy);
            slate.Set("enemyFaction", enemy);

            string due = QuestGenUtility.HardcodedSignalWithQuestID("shuttlesDue");
            string departed = QuestGenUtility.HardcodedSignalWithQuestID("rotatedOut");
            string stranded = QuestGenUtility.HardcodedSignalWithQuestID("rotationFailed");

            int dueTicks = (int)(tuning.warningDays.RandomInRange * GenDate.TicksPerDay);
            quest.Delay(dueTicks, null, outSignalComplete: due,
                expiryInfoPart: "PMC_RotationShuttlesIn".Translate(), expiryInfoPartTip: "PMC_RotationShuttlesOn".Translate());

            int waitTicks = (int)(tuning.shuttleWaitDays * GenDate.TicksPerDay);
            quest.AddPart(new QuestPart_PMCRedeployShuttles
            {
                inSignal = due,
                mapParent = map.Parent,
                waitTicks = waitTicks,
                pawnsPerShuttle = tuning.pawnsPerShuttle,
                maxShuttles = tuning.maxShuttles,
                waitJob = PMC_DefOf.PMC_RotationWait,
                letterLabelKey = "PMC_RotationShuttlesLabel",
                letterTextKey = "PMC_RotationShuttlesText"
            });

            if (enemy != null)
            {
                int waves = tuning.waves.RandomInRange;
                for (int i = 0; i < waves; i++)
                {
                    int at = (int)(waitTicks * (i + 0.5f) / (waves + 0.5f) * Rand.Range(0.8f, 1.1f));
                    quest.Delay(at, () => quest.Raid(map.Parent, points, enemy), inSignalEnable: due);
                }
            }

            quest.AddPart(new QuestPart_PMCRotationEnd
            {
                inSignalEnable = due,
                outSignalDeparted = departed,
                outSignalStranded = stranded,
                introText = "PMC_RotationCreditsIntro".Translate(),
                endingText = "PMC_RotationCreditsEnding".Translate()
            });
            quest.End(QuestEndOutcome.Success, inSignal: departed, sendStandardLetter: false);
            quest.End(QuestEndOutcome.Fail, inSignal: stranded, sendStandardLetter: true);

            slate.Set("dueDays", (dueTicks / (float)GenDate.TicksPerDay).ToString("0.#"));
            slate.Set("waitDays", tuning.shuttleWaitDays.ToString("0.#"));
            slate.Set("campaignsWon", CampaignManager.Current?.Wins ?? 0);
        }
    }

    /// <summary>
    /// A company shuttle waiting to rotate the unit out. "Lift off" (or the timer) sends this quest's shuttles off
    /// the planet with whoever is aboard; QuestPart_PMCRotationEnd then decides how the tour ends.
    /// </summary>
    public class ShipJob_PMCRotationWait : ShipJob_PMCRedeployWait
    {
        protected override string LiftOffLabelKey => "PMC_RotationLiftOff";

        protected override string LiftOffDescKey => "PMC_RotationLiftOffDesc";

        protected override void SendAway()
        {
            List<Pawn> aboard = transportShip.TransporterComp.innerContainer.OfType<Pawn>().ToList();
            quest?.PartsListForReading.OfType<QuestPart_PMCRotationEnd>().FirstOrDefault()?.Notify_Departing(transportShip, aboard);
            var flyAway = (ShipJob_FlyAway)ShipJobMaker.MakeShipJob(ShipJobDefOf.FlyAway);
            flyAway.dropMode = TransportShipDropMode.None;
            transportShip.SetNextJob(flyAway);
            transportShip.TryGetNextJob();
        }

        public override string ShipThingExtraInspectString()
        {
            if (departTick < 0)
                return null;
            return "PMC_RotationShuttleDeparts".Translate((departTick - Find.TickManager.TicksGame).ToStringTicksToPeriod().Named("TIME"));
        }
    }

    /// <summary>
    /// Watches the rotation shuttles. Once none are left waiting, the tour ends: with a member gone, the credits
    /// roll for everyone who left; otherwise (no member aboard, or every shuttle destroyed) the rotation failed.
    /// </summary>
    public class QuestPart_PMCRotationEnd : QuestPartActivable
    {
        public string outSignalDeparted;
        public string outSignalStranded;
        public string introText;
        public string endingText;
        private List<Pawn> departed = new List<Pawn>();
        private List<TransportShip> departedShips = new List<TransportShip>();
        private bool finished;

        public IReadOnlyList<Pawn> Departed => departed;

        public void Notify_Departing(TransportShip ship, List<Pawn> pawns)
        {
            if (ship != null && !departedShips.Contains(ship))
                departedShips.Add(ship);
            foreach (Pawn pawn in pawns)
            {
                if (!departed.Contains(pawn))
                    departed.Add(pawn);
            }
        }

        public override void QuestPartTick()
        {
            base.QuestPartTick();
            if (finished || Find.TickManager.TicksGame % 60 != 0)
                return;
            QuestPart_PMCRedeployShuttles shuttles = quest.PartsListForReading.OfType<QuestPart_PMCRedeployShuttles>().FirstOrDefault();
            if (shuttles == null || shuttles.Ships.Count == 0)
                return;
            // Still to come: landing or waiting. Gone: lifted off, or the shuttle was destroyed.
            bool anyWaiting = shuttles.Ships.Any(s => s != null && !departedShips.Contains(s) && s.shipThing != null && !s.shipThing.Destroyed);
            if (!anyWaiting)
                Finish();
        }

        /// <summary>Ends the tour now: credits if a member left, otherwise a failed rotation.</summary>
        public void Finish()
        {
            finished = true;
            List<Pawn> gone = departed.Where(p => p != null).ToList();
            if (!gone.Any(p => !p.Dead && Membership.IsMember(p)))
            {
                Find.SignalManager.SendSignal(new Signal(outSignalStranded));
                return;
            }
            if (!Find.TickManager.Paused)
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            var names = new StringBuilder();
            foreach (Pawn pawn in gone)
                names.AppendLine("   " + pawn.LabelCap);
            Find.StoryWatcher.statsRecord.colonistsLaunched += gone.Count(p => p.IsColonist);
            Find.SignalManager.SendSignal(new Signal(outSignalDeparted));
            if (!ShipCountdown.CountingDown)
                ShipCountdown.InitiateCountdown(GameVictoryUtility.MakeEndCredits(introText, endingText, names.ToString()));
            foreach (Pawn pawn in gone)
            {
                if (!pawn.Destroyed)
                    pawn.Destroy();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref outSignalDeparted, "outSignalDeparted");
            Scribe_Values.Look(ref outSignalStranded, "outSignalStranded");
            Scribe_Values.Look(ref introText, "introText");
            Scribe_Values.Look(ref endingText, "endingText");
            Scribe_Collections.Look(ref departed, "departed", LookMode.Reference);
            Scribe_Collections.Look(ref departedShips, "departedShips", LookMode.Reference);
            Scribe_Values.Look(ref finished, "finished");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                departed ??= new List<Pawn>();
                departedShips ??= new List<TransportShip>();
                departedShips.RemoveAll(s => s == null);
                departed.RemoveAll(p => p == null);
            }
        }
    }
}
