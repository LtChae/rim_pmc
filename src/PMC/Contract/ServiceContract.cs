using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Whether the colony serves a company, and which one. Until it signs, every company is just another neutral
    /// faction and every HQ system (supply, contracts, redeployment, the chain of command, follower policies) stays
    /// dormant. Signing pins the chosen company (the employer) as an ally at full standing and makes the employer's
    /// enemies, rival companies included, the colony's enemies; mid-game, HQ then sends an officer to found the unit.
    /// Colonies sign at a company's comms console entry or by accepting a company's one-off offer. The PMC scenario
    /// starts signed with a random company. Owned and saved by PMCGameComponent.
    /// </summary>
    public class ServiceContract : IExposable
    {
        public const int NotScheduled = -1;

        private enum State { Unknown, Unsigned, Signed }

        private State state = State.Unknown;
        private Faction employer;
        private int offerDueTick = NotScheduled;
        private bool offerSent;
        private Quest pendingOffer;

        public static ServiceContract Current => PMCGameComponent.Instance?.Contract;

        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        /// <summary>The gate every HQ system asks.</summary>
        public static bool Signed => Current?.state == State.Signed;

        /// <summary>The company the colony serves; null while unsigned.</summary>
        public Faction Employer => state == State.Signed ? employer : null;

        public bool Determined => state != State.Unknown;

        public bool OfferSent => offerSent;

        public int OfferDueTick => offerDueTick;

        public Quest PendingOffer => pendingOffer;

        public static AcceptanceReport CanSign(Faction company)
        {
            if (company == null || !PMCFaction.IsPMC(company) || company.defeated)
                return "PMC_CannotSign_NoCompany".Translate();
            if (Signed)
                return "PMC_CannotSign_AlreadySigned".Translate();
            if (company.HostileTo(Faction.OfPlayer))
                return "PMC_CannotSign_Hostile".Translate(company.Named("FACTION"));
            if (Find.AnyPlayerHomeMap == null)
                return "PMC_CannotSign_NoHome".Translate();
            return true;
        }

        /// <summary>
        /// Signs the colony on with <paramref name="company"/>. With <paramref name="sendFoundingOfficer"/>, HQ flies
        /// in a second lieutenant with the unit colors and a supply beacon. The scenario signs without one, since it
        /// brings its own officer.
        /// </summary>
        public static bool Sign(Map map, Faction company, bool sendFoundingOfficer)
        {
            ServiceContract contract = Current;
            if (contract == null || !PMCFaction.IsPMC(company) || contract.state == State.Signed)
                return false;
            contract.state = State.Signed;
            contract.employer = company;
            contract.offerDueTick = NotScheduled;
            PMCGameComponent.PinAlliance(company, resetStanding: true);
            List<Faction> enemies = RivalRelations.InheritEnemies(company);
            PMCMod.Debug($"service contract signed with {company.Name}; {enemies.Count} new enemies");
            if (!sendFoundingOfficer)
                return true;

            Quest founding = Replacements.SendFoundingOfficer(map);
            if (founding != null)
                CommandState.Current?.SetPendingReplacement(founding);
            string text = "PMC_ContractSignedText".Translate(company.Named("FACTION"));
            if (enemies.Count > 0)
                text += "\n\n" + RivalRelations.EnemiesText(company, enemies);
            Find.LetterStack.ReceiveLetter("PMC_ContractSignedLabel".Translate(), text + "\n\n" + "PMC_WelcomeText".Translate(),
                LetterDefOf.PositiveEvent, LookTargets.Invalid, company, founding);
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
        /// Saves from before rival companies had a single company, which becomes the employer.
        /// Returns true when an old save was found unsigned, so the caller unpins the alliance once.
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

        /// <summary>
        /// A signed save from before rival companies had a single company: it becomes the employer. Runs after the
        /// game component has made sure a company exists.
        /// </summary>
        public void EnsureEmployer()
        {
            if (state != State.Signed || (employer != null && !employer.defeated))
                return;
            employer = PMCFaction.All.FirstOrDefault();
            PMCMod.Debug($"service contract employer set: {employer?.Name ?? "none"}");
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
            if (Offer() == null)
                offerDueTick = now + (int)(Tuning.contractOfferRetryDays * GenDate.TicksPerDay);
        }

        /// <summary>
        /// Sends the offer now, from <paramref name="company"/> or else a random company the colony could sign with.
        /// Null if it can't run.
        /// </summary>
        public Quest Offer(Faction company = null)
        {
            company ??= PMCFaction.All.Where(f => CanSign(f).Accepted).RandomElementWithFallback();
            if (company == null || !CanSign(company).Accepted)
                return null;
            Quest quest = Contracts.Generate(PMC_DefOf.PMC_ServiceOffer, sendLetter: true, company: company);
            if (quest != null)
            {
                offerSent = true;
                pendingOffer = quest;
                PMCMod.Debug($"service contract offered by {company.Name}");
            }
            return quest;
        }

        /// <summary>Back to unsigned (tests, debug). Doesn't touch the faction relations.</summary>
        public void ResetForTest()
        {
            state = State.Unsigned;
            employer = null;
            offerSent = false;
            offerDueTick = NotScheduled;
            pendingOffer = null;
        }

        public override string ToString() => $"contract {state} with {employer?.Name ?? "nobody"}, offer sent {offerSent}, due {offerDueTick}";

        public void ExposeData()
        {
            Scribe_Values.Look(ref state, "state", State.Unknown);
            Scribe_References.Look(ref employer, "employer");
            Scribe_Values.Look(ref offerDueTick, "offerDueTick", NotScheduled);
            Scribe_Values.Look(ref offerSent, "offerSent");
            Scribe_References.Look(ref pendingOffer, "pendingOffer");
        }
    }
}
