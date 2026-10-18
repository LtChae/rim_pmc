using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Whether the colony serves the company. Until it signs, the company is just another neutral faction and every
    /// HQ system (supply, contracts, redeployment, the chain of command, follower policies) stays dormant. Signing
    /// pins the company as an ally at full standing; mid-game, HQ then sends an officer to found the unit.
    /// Colonies sign at the comms console or by accepting HQ's one-off offer. The PMC scenario starts signed.
    /// Owned and saved by PMCGameComponent.
    /// </summary>
    public class ServiceContract : IExposable
    {
        public const int NotScheduled = -1;

        private enum State { Unknown, Unsigned, Signed }

        private State state = State.Unknown;
        private int offerDueTick = NotScheduled;
        private bool offerSent;
        private Quest pendingOffer;

        public static ServiceContract Current => PMCGameComponent.Instance?.Contract;

        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        /// <summary>The gate every HQ system asks.</summary>
        public static bool Signed => Current?.state == State.Signed;

        public bool Determined => state != State.Unknown;

        public bool OfferSent => offerSent;

        public int OfferDueTick => offerDueTick;

        public Quest PendingOffer => pendingOffer;

        public static AcceptanceReport CanSign()
        {
            Faction pmc = PMCFaction.Faction;
            if (pmc == null)
                return "PMC_CannotSign_NoCompany".Translate();
            if (Signed)
                return "PMC_CannotSign_AlreadySigned".Translate();
            if (pmc.HostileTo(Faction.OfPlayer))
                return "PMC_CannotSign_Hostile".Translate(pmc.Named("FACTION"));
            if (Find.AnyPlayerHomeMap == null)
                return "PMC_CannotSign_NoHome".Translate();
            return true;
        }

        /// <summary>
        /// Signs the colony on. With <paramref name="sendFoundingOfficer"/>, HQ flies in a second lieutenant with the
        /// unit colors and a supply beacon. The scenario signs without one, since it brings its own officer.
        /// </summary>
        public static bool Sign(Map map, bool sendFoundingOfficer)
        {
            ServiceContract contract = Current;
            Faction pmc = PMCFaction.Faction;
            if (contract == null || pmc == null || contract.state == State.Signed)
                return false;
            contract.state = State.Signed;
            contract.offerDueTick = NotScheduled;
            PMCGameComponent.PinAlliance(pmc, resetStanding: true);
            PMCMod.Debug("service contract signed");
            if (!sendFoundingOfficer)
                return true;

            Quest founding = Replacements.SendFoundingOfficer(map);
            if (founding != null)
                CommandState.Current?.SetPendingReplacement(founding);
            Find.LetterStack.ReceiveLetter("PMC_ContractSignedLabel".Translate(),
                "PMC_ContractSignedText".Translate(pmc.Named("FACTION")) + "\n\n" + "PMC_WelcomeText".Translate(),
                LetterDefOf.PositiveEvent, LookTargets.Invalid, pmc, founding);
            return true;
        }

        /// <summary>A new game is unsigned unless the scenario already signed it (it runs first).</summary>
        public void Notify_StartedNewGame()
        {
            if (state == State.Unknown)
                state = State.Unsigned;
        }

        /// <summary>
        /// Saves from before service contracts: a colony that already serves (ranked members, the PMC scenario, or a
        /// company quest under way) counts as signed. Anything else was a plain colony with the company pinned to it.
        /// Returns true when such a save was found unsigned, so the caller unpins the alliance once.
        /// </summary>
        public bool Notify_LoadedGame()
        {
            if (state != State.Unknown)
                return false;
            bool serving = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(Membership.IsMember)
                || Find.Scenario.AllParts.Any(p => p is ScenPart_PMCUnit)
                || Find.QuestManager.QuestsListForReading.Any(q => q.State == QuestState.Ongoing && q.root != null && q.root.defName.StartsWith("PMC_"));
            state = serving ? State.Signed : State.Unsigned;
            PMCMod.Debug($"service contract migrated: {state}");
            return !serving;
        }

        /// <summary>Sends HQ's one-off offer some days into an unsigned game. Called from the component tick.</summary>
        public void Update(int now)
        {
            if (state != State.Unsigned || offerSent)
                return;
            if (offerDueTick == NotScheduled)
            {
                offerDueTick = now + (int)(Tuning.contractOfferDays.RandomInRange * GenDate.TicksPerDay);
                return;
            }
            if (now < offerDueTick)
                return;
            if (!CanSign().Accepted || Offer() == null)
                offerDueTick = now + (int)(Tuning.contractOfferRetryDays * GenDate.TicksPerDay);
        }

        /// <summary>Sends the offer now. Null if it can't run.</summary>
        public Quest Offer()
        {
            Quest quest = Contracts.Generate(PMC_DefOf.PMC_ServiceOffer, sendLetter: true);
            if (quest != null)
            {
                offerSent = true;
                pendingOffer = quest;
                PMCMod.Debug("service contract offered");
            }
            return quest;
        }

        /// <summary>Back to unsigned (tests, debug). Doesn't touch the faction relation.</summary>
        public void ResetForTest()
        {
            state = State.Unsigned;
            offerSent = false;
            offerDueTick = NotScheduled;
            pendingOffer = null;
        }

        public override string ToString() => $"contract {state}, offer sent {offerSent}, due {offerDueTick}";

        public void ExposeData()
        {
            Scribe_Values.Look(ref state, "state", State.Unknown);
            Scribe_Values.Look(ref offerDueTick, "offerDueTick", NotScheduled);
            Scribe_Values.Look(ref offerSent, "offerSent");
            Scribe_References.Look(ref pendingOffer, "pendingOffer");
        }
    }
}
