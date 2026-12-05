using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PMC
{
    /// <summary>
    /// Worker of the PMC_PatrolWaypoint part, which every Patrol threat site carries. Decides when the waypoint is
    /// swept and sends "Swept" (SUBJECT: the site) once. Vanilla's AllEnemiesDefeated can't be used: an ambush has no
    /// pawns until its trigger fires, so it reads as defeated on arrival, and dormant enemies hidden in fog keep it
    /// from ever firing. Here, an ambush springs on its own an hour after the patrol arrives (or earlier, when someone
    /// walks into it), and the waypoint is swept once a colonist is on the map, no ambush is still waiting, and no
    /// awake enemy is left (fogged or not). Dormant enemies count only where the patrol can see them.
    /// </summary>
    public class SitePartWorker_PMCPatrolWaypoint : SitePartWorker
    {
        public const string SweptSignal = "Swept";

        /// <summary>An ambush nobody walked into springs this long after the map was made.</summary>
        public const int AmbushSpringTicks = GenDate.TicksPerHour;

        private const int CheckInterval = 120;

        public override void SitePartWorkerTick(SitePart sitePart)
        {
            base.SitePartWorkerTick(sitePart);
            Site site = sitePart.site;
            if (site != null && site.IsHashIntervalTick(CheckInterval))
                Advance(site);
        }

        /// <summary>Springs a waiting ambush once its time is up, then sweeps the waypoint when it is clear.</summary>
        public static void Advance(Site site)
        {
            if (!site.HasMap || PatrolWaypoints.IsSwept(site))
                return;
            Map map = site.Map;
            if (map.mapPawns.FreeColonistsSpawnedCount == 0)
                return;
            List<Thing> ambushes = map.listerThings.ThingsOfDef(ThingDefOf.SignalAction_Ambush);
            if (ambushes.Count > 0)
            {
                if (Find.TickManager.TicksGame - map.generationTick >= AmbushSpringTicks)
                {
                    foreach (string tag in ambushes.OfType<SignalAction>().Select(a => a.signalTag).Distinct().ToList())
                        Find.SignalManager.SendSignal(new Signal(tag));
                }
                return;
            }
            if (PatrolWaypoints.AnyThreatLeft(map))
                return;
            PatrolWaypoints.Sweep(site);
        }
    }

    public static class PatrolWaypoints
    {
        private static HashSet<int> Swept => PMCGameComponent.Instance?.SweptWaypoints;

        public static bool IsSwept(WorldObject waypoint) => Swept?.Contains(waypoint.ID) == true;

        public static bool IsWaypoint(Site site) => site?.parts != null && site.parts.Any(p => p.def == PMC_DefOf.PMC_PatrolWaypoint);

        /// <summary>Awake enemies anywhere on the map, or dormant ones the patrol can see.</summary>
        public static bool AnyThreatLeft(Map map) =>
            GenHostility.AnyHostileActiveThreatToPlayer(map, countDormantPawnsAsHostile: false, canBeFogged: true)
            || GenHostility.AnyHostileActiveThreatToPlayer(map, countDormantPawnsAsHostile: true, canBeFogged: false);

        public static void Sweep(Site site)
        {
            if (Swept == null || !Swept.Add(site.ID))
                return;
            PMCMod.Debug($"patrol waypoint {site.ID} swept");
            QuestUtility.SendQuestTargetSignals(site.questTags, SitePartWorker_PMCPatrolWaypoint.SweptSignal, site.Named("SUBJECT"));
            Messages.Message("PMC_WaypointSweptSite".Translate(), site, MessageTypeDefOf.PositiveEvent);
        }

        /// <summary>
        /// Repairs Patrols that can no longer finish: a waypoint whose world object is gone without having been swept
        /// (older builds let the site vanish when the patrol left its map) counts as swept, so the contract can
        /// still complete. Also forgets swept ids whose world object no longer exists. Returns the signals sent.
        /// </summary>
        public static int RepairStalled()
        {
            int sent = 0;
            var tagsAlive = new HashSet<string>();
            foreach (WorldObject o in Find.WorldObjects.AllWorldObjects)
            {
                if (o.questTags != null)
                    tagsAlive.AddRange(o.questTags);
            }
            foreach (Quest quest in Find.QuestManager.QuestsListForReading)
            {
                if (quest.State != QuestState.Ongoing || quest.root != PMC_DefOf.PMC_Patrol)
                    continue;
                foreach (QuestPart_PassAll pass in quest.PartsListForReading.OfType<QuestPart_PassAll>())
                {
                    if (pass.outSignal == null || !pass.outSignal.EndsWith(".patrolDone"))
                        continue;
                    List<bool> received = Traverse.Create(pass).Field("signalsReceived").GetValue<List<bool>>() ?? new List<bool>();
                    for (int i = 0; i < pass.inSignals.Count; i++)
                    {
                        if (i < received.Count && received[i])
                            continue;
                        string signal = pass.inSignals[i];
                        int dot = signal.LastIndexOf('.');
                        if (dot <= 0 || tagsAlive.Contains(signal.Substring(0, dot)))
                            continue;
                        PMCMod.Debug($"patrol repair: {signal} (waypoint gone without a sweep)");
                        Find.SignalManager.SendSignal(new Signal(signal));
                        sent++;
                        if (quest.State != QuestState.Ongoing)
                            break;
                    }
                }
            }
            Swept?.RemoveWhere(id => !Find.WorldObjects.AllWorldObjects.Any(o => o.ID == id));
            return sent;
        }
    }

    /// <summary>
    /// A Patrol waypoint the patrol leaves before sweeping stays on the world map (its map is still dropped), so the
    /// patrol can come back. Vanilla would remove the site with the map and strand the contract.
    /// </summary>
    [HarmonyPatch(typeof(Site), nameof(Site.ShouldRemoveMapNow))]
    public static class Patch_Site_ShouldRemoveMapNow
    {
        public static void Postfix(Site __instance, ref bool alsoRemoveWorldObject)
        {
            if (alsoRemoveWorldObject && PatrolWaypoints.IsWaypoint(__instance) && !PatrolWaypoints.IsSwept(__instance)
                && !__instance.questTags.NullOrEmpty())
                alsoRemoveWorldObject = false;
        }
    }
}
