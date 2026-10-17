using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Pays a contract's Performance: the pool is split evenly (rounded up) among the unit members alive on the
    /// contract's map when it succeeds. Followers and visitors get nothing.
    /// </summary>
    public class QuestPart_PMCSplitPerformance : QuestPart
    {
        public string inSignal;
        public MapParent mapParent;
        public int pool;

        public override IEnumerable<Faction> InvolvedFactions
        {
            get
            {
                foreach (Faction faction in base.InvolvedFactions)
                    yield return faction;
                if (PMCFaction.Faction != null)
                    yield return PMCFaction.Faction;
            }
        }

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag != inSignal)
                return;
            Dictionary<Pawn, int> paid = Pay(mapParent?.Map, pool);
            if (paid.Count == 0)
                return;
            Faction pmc = PMCFaction.Faction;
            string lines = string.Join("\n", paid.Select(kv => "  - " + kv.Key.LabelShort + ": +" + kv.Value));
            Find.LetterStack.ReceiveLetter("PMC_ContractPaidLabel".Translate(pmc.def.royalFavorLabel.CapitalizeFirst().Named("CURRENCY")),
                "PMC_ContractPaidText".Translate(quest.name.Named("QUEST"), pmc.def.royalFavorLabel.Named("CURRENCY"), lines.Named("LIST")), LetterDefOf.PositiveEvent,
                new LookTargets(paid.Keys), pmc, quest);
        }

        /// <summary>The members who share the pay on this map.</summary>
        public static List<Pawn> Participants(Map map)
        {
            if (map == null)
                return new List<Pawn>();
            return map.mapPawns.PawnsInFaction(Faction.OfPlayer).Where(p => !p.Dead && Membership.IsMember(p)).ToList();
        }

        /// <summary>Splits the pool among the members on the map. Returns what each received.</summary>
        public static Dictionary<Pawn, int> Pay(Map map, int pool)
        {
            var paid = new Dictionary<Pawn, int>();
            Faction pmc = PMCFaction.Faction;
            List<Pawn> members = Participants(map);
            if (pmc == null || pool <= 0 || members.Count == 0)
                return paid;
            int share = Mathf.Max(1, Mathf.CeilToInt(pool / (float)members.Count));
            foreach (Pawn member in members)
            {
                member.royalty.GainFavor(pmc, share);
                paid[member] = share;
            }
            PMCMod.Debug($"contract paid {share} Performance to each of {members.Count} members (pool {pool})");
            return paid;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_References.Look(ref mapParent, "mapParent");
            Scribe_Values.Look(ref pool, "pool");
        }
    }
}
