using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Keeps the employer's quartermaster ship over every home map while the colony is under contract, and recalls it
    /// when the contract ends. Called from the game component's sweep. Vanilla removes it by itself if the employer
    /// turns hostile; it comes back on the next sweep once the colony serves again. While HQ has called it away
    /// (IncidentWorker_PMCQuartermasterAway) it stays out of orbit, and comes back when the absence ends.
    /// </summary>
    public static class Quartermaster
    {
        public static QuartermasterShip ShipOver(Map map) => map?.passingShipManager.passingShips.OfType<QuartermasterShip>().FirstOrDefault();

        public static void EnsureAll()
        {
            PMCGameComponent comp = PMCGameComponent.Instance;
            Faction employer = ServiceContract.Signed ? PMCFaction.Faction : null;
            bool away = comp != null && comp.QuartermasterAway;
            if (employer == null)
                comp?.TakeQuartermasterReturn();
            bool returning = employer != null && !away && comp != null && comp.TakeQuartermasterReturn();
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
                Ensure(maps[i], employer, away, returning);
        }

        private static void Ensure(Map map, Faction employer, bool away, bool returning)
        {
            bool wanted = employer != null && map.IsPlayerHome && !employer.HostileTo(Faction.OfPlayer);
            foreach (QuartermasterShip ship in map.passingShipManager.passingShips.OfType<QuartermasterShip>().ToList())
            {
                if (!wanted || away || ship.Faction != employer || ShipOver(map) != ship)
                    // The away letter already explains the absence; the usual "left orbit" message would contradict it.
                    ship.Recall(silent: wanted && away);
            }
            if (!wanted || away || ShipOver(map) != null)
                return;
            var arrived = new QuartermasterShip(employer);
            map.passingShipManager.AddShip(arrived);
            arrived.Restock();
            arrived.WasAnnounced = true;
            string key = returning ? "PMC_QuartermasterReturned" : "PMC_QuartermasterArrived";
            Messages.Message(key.Translate(arrived.name, employer.Named("FACTION")), MessageTypeDefOf.PositiveEvent, historical: false);
            PMCMod.Debug($"quartermaster in orbit over {map}");
        }

        /// <summary>Recalls every quartermaster ship without a message (the caller explains why).</summary>
        public static void RecallAllSilently()
        {
            foreach (Map map in Find.Maps)
            {
                foreach (QuartermasterShip ship in map.passingShipManager.passingShips.OfType<QuartermasterShip>().ToList())
                    ship.Recall(silent: true);
            }
        }
    }
}
