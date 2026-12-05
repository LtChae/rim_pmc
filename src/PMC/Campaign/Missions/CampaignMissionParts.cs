using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI.Group;

namespace PMC
{
    /// <summary>Reconnaissance won: the enemy FOB goes on the world map where the observation post saw it.</summary>
    public class QuestPart_PMCMarkEnemyFOB : QuestPart
    {
        public string inSignal;
        public PlanetTile tile = PlanetTile.Invalid;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag != inSignal)
                return;
            CampaignManager manager = CampaignManager.Current;
            if (manager == null || !manager.InCampaign)
                return;
            PlanetTile at = tile.Valid ? tile : CampaignManager.FindFOBTile(manager.Target);
            manager.PlaceEnemyFOB(at);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_Values.Look(ref tile, "tile", PlanetTile.Invalid);
        }
    }

    /// <summary>
    /// Pawns kept with the quest until the site's map exists, then spawned near its center and set to hold there
    /// (a convoy halted on the road, an officer and bodyguard visiting an outpost).
    /// </summary>
    public class QuestPart_PMCSpawnSitePawns : QuestPart
    {
        public string inSignal;
        public List<Pawn> pawns = new List<Pawn>();
        public float radius = 8f;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag != inSignal || pawns.Count == 0 || !signal.args.TryGetArg("SUBJECT", out MapParent parent) || parent.Map == null)
                return;
            Map map = parent.Map;
            IntVec3 center = MapGenerator.TryGetVar(GenStep_PMCOutpost.RectVar, out CellRect rect) ? rect.CenterCell : map.Center;
            var spawned = new List<Pawn>();
            foreach (Pawn pawn in pawns)
            {
                if (pawn == null || pawn.Dead || pawn.Spawned)
                    continue;
                if (!CellFinder.TryFindRandomCellNear(center, map, (int)radius, c => c.Standable(map) && !c.Fogged(map), out IntVec3 cell)
                    && !CellFinder.TryFindRandomCellNear(center, map, (int)radius * 3, c => c.Standable(map), out cell))
                {
                    cell = CellFinder.RandomClosewalkCellNear(center, map, (int)radius);
                }
                GenSpawn.Spawn(pawn, cell, map);
                spawned.Add(pawn);
            }
            pawns.Clear();
            if (spawned.Count > 0)
                LordMaker.MakeNewLord(spawned[0].Faction, new LordJob_DefendPoint(center, radius, radius * 2f), map, spawned);
        }

        public override void Cleanup()
        {
            base.Cleanup();
            // Pawns never spawned (the site was never visited) go nowhere; discard them with the quest.
            foreach (Pawn pawn in pawns)
            {
                if (pawn != null && !pawn.Spawned && !pawn.Destroyed && !pawn.IsWorldPawn())
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
            }
            pawns.Clear();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref inSignal, "inSignal");
            Scribe_Collections.Look(ref pawns, "pawns", LookMode.Deep);
            Scribe_Values.Look(ref radius, "radius", 8f);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                pawns ??= new List<Pawn>();
        }
    }

    /// <summary>
    /// The high-value target: killed (anywhere) sends <see cref="outSignalKilled"/>; brought to a home map as the
    /// colony's prisoner sends <see cref="outSignalCaptured"/>, after raising the contract's Performance pool and
    /// sending the extra Intel. The members on the site when the target falls are recorded for the pay, since the
    /// site may be gone by the time a prisoner reaches home.
    /// </summary>
    public class QuestPart_PMCHighValueTarget : QuestPartActivable
    {
        public Pawn target;
        public Site site;
        public string inSignalArrested;
        public string outSignalKilled;
        public string outSignalCaptured;
        public float captureBonusFactor = 0.5f;
        public int captureIntel = 3;
        private bool done;

        private QuestPart_PMCSplitPerformance Split => quest.PartsListForReading.OfType<QuestPart_PMCSplitPerformance>().FirstOrDefault();

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag == inSignalArrested)
                Split?.RecordPresent(site?.Map);
        }

        public override void Notify_PawnKilled(Pawn pawn, DamageInfo? dinfo)
        {
            base.Notify_PawnKilled(pawn, dinfo);
            if (done || pawn != target || State != QuestPartState.Enabled)
                return;
            done = true;
            Split?.RecordPresent(site?.Map);
            Find.SignalManager.SendSignal(new Signal(outSignalKilled, pawn.Named("SUBJECT")));
        }

        public override void QuestPartTick()
        {
            base.QuestPartTick();
            if (done || Find.TickManager.TicksGame % 250 != 0 || target == null || target.Dead)
                return;
            if (!target.IsPrisonerOfColony || target.MapHeld?.IsPlayerHome != true)
                return;
            done = true;
            QuestPart_PMCSplitPerformance split = Split;
            if (split != null)
                split.pool += UnityEngine.Mathf.RoundToInt(split.pool * captureBonusFactor);
            CampaignRewards.Deliver(captureIntel, quest);
            Complete(target.Named("SUBJECT"));
            Find.SignalManager.SendSignal(new Signal(outSignalCaptured, target.Named("SUBJECT")));
        }

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                foreach (GlobalTargetInfo t in base.QuestLookTargets)
                    yield return t;
                if (target != null && target.SpawnedOrAnyParentSpawned)
                    yield return target;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref target, "target");
            Scribe_References.Look(ref site, "site");
            Scribe_Values.Look(ref inSignalArrested, "inSignalArrested");
            Scribe_Values.Look(ref outSignalKilled, "outSignalKilled");
            Scribe_Values.Look(ref outSignalCaptured, "outSignalCaptured");
            Scribe_Values.Look(ref captureBonusFactor, "captureBonusFactor", 0.5f);
            Scribe_Values.Look(ref captureIntel, "captureIntel", 3);
            Scribe_Values.Look(ref done, "done");
        }
    }
}
