using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The employer's quartermaster: a trade ship that stays in orbit for as long as the contract does. Vanilla sends
    /// passing ships away when their timer runs out or when the player calls in a trader; this one ignores both and
    /// only leaves when <see cref="Quartermaster"/> recalls it. Restocks on its own schedule.
    /// </summary>
    public class QuartermasterShip : TradeShip
    {
        public const int RestockIntervalTicks = 15 * GenDate.TicksPerDay;
        private const int StayTicks = 100 * GenDate.TicksPerDay;

        private int nextRestockTick = -1;
        private bool recalled;

        public QuartermasterShip()
        {
        }

        public QuartermasterShip(Faction employer) : base(PMC_DefOf.PMC_Quartermaster, employer)
        {
            name = "PMC_QuartermasterName".Translate(employer.Named("FACTION"));
            ticksUntilDeparture = StayTicks;
        }

        public int NextRestockTick => nextRestockTick;

        public override string FullTitle => name;

        public override string GetCallLabel() => name;

        /// <summary>Clears the hold and loads fresh stock, then schedules the next restock.</summary>
        public void Restock()
        {
            GetDirectlyHeldThings().ClearAndDestroyContentsOrPassToWorld();
            GenerateThings();
            nextRestockTick = Find.TickManager.TicksGame + RestockIntervalTicks;
        }

        public override void PassingShipTick()
        {
            ticksUntilDeparture = StayTicks;
            base.PassingShipTick();
            if (nextRestockTick >= 0 && Find.TickManager.TicksGame >= nextRestockTick)
                Restock();
        }

        /// <summary>Only a recall sends the quartermaster away.</summary>
        public override void Depart() => Depart(silent: false);

        private void Depart(bool silent)
        {
            if (!recalled)
                return;
            if (!silent)
                Messages.Message("PMC_QuartermasterLeft".Translate(name), MessageTypeDefOf.NeutralEvent, historical: false);
            passingShipManager.RemoveShip(this);
            GetDirectlyHeldThings().ClearAndDestroyContentsOrPassToWorld();
        }

        /// <param name="silent">Leave without the "left orbit" message, when the caller explains the departure itself.</param>
        public void Recall(bool silent = false)
        {
            recalled = true;
            Depart(silent);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextRestockTick, "nextRestockTick", -1);
            Scribe_Values.Look(ref recalled, "recalled");
        }
    }
}
