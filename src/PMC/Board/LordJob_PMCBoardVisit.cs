using RimWorld;
using Verse;
using Verse.AI.Group;

namespace PMC
{
    /// <summary>
    /// The promotion board's senior officer: holds near the unit colors until the board is done, the wait runs out,
    /// or the visit turns dangerous, then boards the shuttle home.
    /// </summary>
    public class LordJob_PMCBoardVisit : LordJob
    {
        public const string DoneSignal = "BoardDone";
        public const string AdjournedSignal = "Adjourned";
        public const string AttackedSignal = "BeingAttacked";

        public Pawn visitor;
        public Thing shuttle;
        public IntVec3 spot;
        public int waitTicks;

        private LordToil waitToil;

        public LordJob_PMCBoardVisit()
        {
        }

        public LordJob_PMCBoardVisit(Pawn visitor, Thing shuttle, IntVec3 spot, int waitTicks)
        {
            this.visitor = visitor;
            this.shuttle = shuttle;
            this.spot = spot;
            this.waitTicks = waitTicks;
        }

        public override bool AlwaysShowWeapon => true;

        /// <summary>The visitor is on the map and ready to hold the board.</summary>
        public bool Waiting => lord != null && lord.CurLordToil == waitToil && visitor != null && visitor.Spawned && !visitor.Downed && !visitor.Dead;

        public override StateGraph CreateGraph()
        {
            var graph = new StateGraph();
            waitToil = new LordToil_DefendPoint(spot, 4f, 3f);
            graph.AddToil(waitToil);
            LordToil leave = shuttle != null && !shuttle.Destroyed ? new LordToil_EnterShuttleOrLeave(shuttle) : (LordToil)new LordToil_ExitMap();
            graph.AddToil(leave);

            var done = new Transition(waitToil, leave);
            done.AddTrigger(new Trigger_Custom(signal => signal.type == TriggerSignalType.Signal && IsQuestSignal(signal, DoneSignal)));
            graph.AddTransition(done);

            var timeout = new Transition(waitToil, leave);
            timeout.AddTrigger(new Trigger_TicksPassed(waitTicks));
            timeout.AddPostAction(new TransitionAction_Custom(() => QuestUtility.SendQuestTargetSignals(lord.questTags, AdjournedSignal, lord.Named("SUBJECT"))));
            graph.AddTransition(timeout);

            var danger = new Transition(waitToil, leave);
            danger.AddTrigger(new Trigger_PawnHarmed(1f, requireInstigatorWithFaction: true, Map.ParentFaction));
            danger.AddTrigger(new Trigger_BecamePlayerEnemy());
            danger.AddPostAction(new TransitionAction_Custom(() => QuestUtility.SendQuestTargetSignals(lord.questTags, AttackedSignal, lord.Named("SUBJECT"))));
            graph.AddTransition(danger);
            return graph;
        }

        private bool IsQuestSignal(TriggerSignal signal, string suffix)
        {
            if (lord.questTags == null)
                return false;
            for (int i = 0; i < lord.questTags.Count; i++)
            {
                if (signal.signal.tag == lord.questTags[i] + "." + suffix)
                    return true;
            }
            return false;
        }

        /// <summary>Tells the quest and this lord that the board has sat: the visitor goes home.</summary>
        public void FinishBoard()
        {
            QuestUtility.SendQuestTargetSignals(lord.questTags, DoneSignal, lord.Named("SUBJECT"));
        }

        public override void ExposeData()
        {
            Scribe_References.Look(ref visitor, "visitor");
            Scribe_References.Look(ref shuttle, "shuttle");
            Scribe_Values.Look(ref spot, "spot");
            Scribe_Values.Look(ref waitTicks, "waitTicks");
        }
    }
}
