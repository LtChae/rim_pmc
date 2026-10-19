using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Keeps the employer's quartermaster ship over every home map while the colony is under contract, and recalls it
    /// when the contract ends. Called from the game component's sweep. Vanilla removes it by itself if the employer
    /// turns hostile; it comes back on the next sweep once the colony serves again.
    /// </summary>
    public static class Quartermaster
    {
        public static QuartermasterShip ShipOver(Map map) => map?.passingShipManager.passingShips.OfType<QuartermasterShip>().FirstOrDefault();

        public static void EnsureAll()
        {
            Faction employer = ServiceContract.Signed ? PMCFaction.Faction : null;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
                Ensure(maps[i], employer);
        }

        private static void Ensure(Map map, Faction employer)
        {
            bool wanted = employer != null && map.IsPlayerHome && !employer.HostileTo(Faction.OfPlayer);
            foreach (QuartermasterShip ship in map.passingShipManager.passingShips.OfType<QuartermasterShip>().ToList())
            {
                if (!wanted || ship.Faction != employer || ShipOver(map) != ship)
                    ship.Recall();
            }
            if (!wanted || ShipOver(map) != null)
                return;
            var arrived = new QuartermasterShip(employer);
            map.passingShipManager.AddShip(arrived);
            arrived.Restock();
            arrived.WasAnnounced = true;
            Messages.Message("PMC_QuartermasterArrived".Translate(arrived.name, employer.Named("FACTION")), MessageTypeDefOf.PositiveEvent, historical: false);
            PMCMod.Debug($"quartermaster in orbit over {map}");
        }
    }
}
