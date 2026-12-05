using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.AI.Group;

namespace PMC
{
    /// <summary>
    /// Sends outSignal once every group of a tagged raid is gone. A raid that arrives in several groups makes one
    /// lord per group, all with the same quest tag, and each sends AllEnemiesDefeated when it is destroyed (killed or
    /// fled); listening to that signal alone ends the wave when the first group leaves.
    /// </summary>
    public class QuestPart_PMCWaveDefeated : QuestPart
    {
        /// <summary>The raid's quest tag (as given to quest.Raid, with the quest ID).</summary>
        public string questTag;
        public string outSignal;
        private bool sent;

        private string InSignal => QuestGenUtility.QuestTagSignal(questTag, QuestUtility.QuestTargetSignalPart_AllEnemiesDefeated);

        /// <summary>
        /// Adds the part for a raid tagged with tag (the same string passed to quest.Raid) and returns the signal it
        /// sends. QuestGen only.
        /// </summary>
        public static string Add(Quest quest, string tag)
        {
            string outSignal = QuestGenUtility.HardcodedSignalWithQuestID(tag + "Defeated");
            quest.AddPart(new QuestPart_PMCWaveDefeated { questTag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID(tag), outSignal = outSignal });
            return outSignal;
        }

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (sent || signal.tag != InSignal || AnyGroupLeft(questTag))
                return;
            sent = true;
            Find.SignalManager.SendSignal(new Signal(outSignal));
        }

        /// <summary>Whether a lord with this quest tag still has pawns on any map.</summary>
        public static bool AnyGroupLeft(string questTag)
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Lord lord in map.lordManager.lords)
                {
                    if (lord.ownedPawns.Count > 0 && lord.questTags != null && lord.questTags.Contains(questTag))
                        return true;
                }
            }
            return false;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref questTag, "questTag");
            Scribe_Values.Look(ref outSignal, "outSignal");
            Scribe_Values.Look(ref sent, "sent");
        }
    }
}
