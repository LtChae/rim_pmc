using System.Collections.Generic;
using Verse;

namespace PMC
{
    public enum RankTrack
    {
        Enlisted,
        Officer
    }

    /// <summary>Marks a RoyalTitleDef as a PMC rank and says which track it belongs to.</summary>
    public class RankExtension : DefModExtension
    {
        public RankTrack track = RankTrack.Enlisted;

        /// <summary>Soldier slots this rank provides (officers, and sergeants). A rank with points does not use a slot itself.</summary>
        public int commandPoints;

        /// <summary>How many staff plans this officer can back at once. Only officers back plans.</summary>
        public int planSlots;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (track == RankTrack.Officer && commandPoints <= 0)
                yield return "officer rank with no commandPoints";
            if (track == RankTrack.Officer && planSlots <= 0)
                yield return "officer rank with no planSlots";
        }
    }
}
