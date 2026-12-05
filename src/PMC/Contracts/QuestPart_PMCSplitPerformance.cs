using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Pays a contract's Performance: when the contract succeeds, the pool is split evenly (rounded up) among the
    /// unit members who took part. Taking part means any of: being on the contract's map at the end, being on a
    /// waypoint's map when one of the record signals arrives (its SUBJECT is the site), in the caravan that swept an
    /// empty waypoint (its CARAVAN arg), or having been deployed by the quest's lend part. Followers and visitors get
    /// nothing.
    /// </summary>
    public class QuestPart_PMCSplitPerformance : QuestPart
    {
        public string inSignal;
        public MapParent mapParent;
        public int pool;
        public List<string> recordSignals = new List<string>();
        public bool payLentPawns;
        private List<Pawn> recorded = new List<Pawn>();

        public IReadOnlyList<Pawn> Recorded => recorded;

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
            if (recordSignals.Contains(signal.tag))
            {
                var present = new List<Pawn>();
                if (signal.args.TryGetArg("SUBJECT", out MapParent site))
                    present.AddRange(Participants(site.Map));
                // A waypoint swept on the world map (PatrolCheckpoint) has no map: the caravan that swept it took part.
                if (signal.args.TryGetArg("CARAVAN", out Caravan caravan))
                    present.AddRange(caravan.PawnsListForReading.Where(p => !p.Dead && Membership.IsMember(p)));
                foreach (Pawn member in present)
                {
                    if (!recorded.Contains(member))
                        recorded.Add(member);
                }
            }
            if (signal.tag != inSignal)
                return;
            Dictionary<Pawn, int> paid = Pay(AllParticipants(), pool);
            if (paid.Count == 0)
                return;
            Faction pmc = PMCFaction.Faction;
            string lines = string.Join("\n", paid.Select(kv => "  - " + kv.Key.LabelShort + ": +" + kv.Value));
            Find.LetterStack.ReceiveLetter("PMC_ContractPaidLabel".Translate(pmc.def.royalFavorLabel.CapitalizeFirst().Named("CURRENCY")),
                "PMC_ContractPaidText".Translate(quest.name.Named("QUEST"), pmc.def.royalFavorLabel.Named("CURRENCY"), lines.Named("LIST")), LetterDefOf.PositiveEvent,
                new LookTargets(paid.Keys), pmc, quest);
        }

        /// <summary>Records the members on <paramref name="map"/> as having taken part (they're paid even if they leave).</summary>
        public void RecordPresent(Map map)
        {
            foreach (Pawn member in Participants(map))
            {
                if (!recorded.Contains(member))
                    recorded.Add(member);
            }
        }

        /// <summary>Everyone who took part so far (members only, alive).</summary>
        public List<Pawn> AllParticipants()
        {
            IEnumerable<Pawn> all = Participants(mapParent?.Map).Concat(recorded);
            if (payLentPawns)
            {
                QuestPart_LendColonistsToFaction lend = quest?.PartsListForReading.OfType<QuestPart_LendColonistsToFaction>().FirstOrDefault();
                if (lend != null)
                    all = all.Concat(lend.LentColonistsListForReading.OfType<Pawn>());
            }
            return all.Where(p => p != null && !p.Dead && Membership.IsMember(p)).Distinct().ToList();
        }

        /// <summary>The members on this map.</summary>
        public static List<Pawn> Participants(Map map)
        {
            if (map == null)
                return new List<Pawn>();
            return map.mapPawns.PawnsInFaction(Faction.OfPlayer).Where(p => !p.Dead && Membership.IsMember(p)).ToList();
        }

        /// <summary>Splits the pool among the members on the map. Returns what each received.</summary>
        public static Dictionary<Pawn, int> Pay(Map map, int pool) => Pay(Participants(map), pool);

        /// <summary>Splits the pool evenly among the given pawns. Returns what each received.</summary>
        public static Dictionary<Pawn, int> Pay(List<Pawn> members, int pool)
        {
            var paid = new Dictionary<Pawn, int>();
            Faction pmc = PMCFaction.Faction;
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

        public override void Notify_PawnDiscarded(Pawn pawn)
        {
            base.Notify_PawnDiscarded(pawn);
            recorded.Remove(pawn);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_References.Look(ref mapParent, "mapParent");
            Scribe_Values.Look(ref pool, "pool");
            Scribe_Collections.Look(ref recordSignals, "recordSignals", LookMode.Value);
            Scribe_Values.Look(ref payLentPawns, "payLentPawns");
            Scribe_Collections.Look(ref recorded, "recorded", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                recordSignals = recordSignals ?? new List<string>();
                recorded = recorded ?? new List<Pawn>();
                recorded.RemoveAll(p => p == null);
            }
        }
    }
}
