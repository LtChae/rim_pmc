using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// The unit's plans, run like research. Officers' staff work produces staff hours, which fund the active plans
    /// in priority order (list order) and then the single current draft. Owned and saved by PMCGameComponent.
    /// Slots are the sum of officers' planSlots; plans past the slot line are shelved (no hours, no effect).
    /// Each plan runs at a tier the player picks: higher tiers cost more to draft and keep up, and do more.
    /// </summary>
    public class PlanManager : IExposable
    {
        public const int UpkeepInterval = 250;

        /// <summary>One staff hour is one in-game hour of work at Planning speed 1.</summary>
        public const float TicksPerStaffHour = GenDate.TicksPerHour;

        /// <summary>Days of history behind the "produced per day" figures.</summary>
        public const int HistoryDays = 3;

        private List<Plan> plans = new List<Plan>();
        private PlanDraft draft;
        private PlanDraft suspended;
        private Plan reserve;
        private List<StaffHourRecord> history = new List<StaffHourRecord>();

        // Recounted at upkeep; -1 = not counted yet (fresh load).
        private int slotsCache = -1;
        private int unitSizeCache = -1;
        private bool actingOnlyCache;

        // Plans shelved at the last upkeep, for the "shelved" message. Null until the first upkeep after load.
        private HashSet<Plan> lastShelved;

        public static PlanManager Current => PMCGameComponent.Instance?.Plans;

        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        /// <summary>Active plans in priority order, shelved ones included (past index Slots).</summary>
        public List<Plan> ActivePlans => plans;

        public PlanDraft Draft => draft;

        public PlanDraft SuspendedDraft => suspended;

        public Plan Reserve => reserve;

        // ---------------- unit size, slots, costs ----------------

        /// <summary>Headcount for plan costs: members counting toward capacity (never followers).</summary>
        public int UnitSize
        {
            get
            {
                if (unitSizeCache < 0)
                    Recount();
                return unitSizeCache;
            }
        }

        /// <summary>Plans that can be active at once.</summary>
        public int Slots
        {
            get
            {
                if (slotsCache < 0)
                    Recount();
                return slotsCache;
            }
        }

        /// <summary>No officer gives a slot, only the acting commander: drafts are limited to Basic.</summary>
        public bool ActingCommandOnly
        {
            get
            {
                if (slotsCache < 0)
                    Recount();
                return actingOnlyCache;
            }
        }

        public void Recount()
        {
            int size = 0, slots = 0;
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction)
            {
                if (!Membership.CountsTowardCapacity(pawn))
                    continue;
                size++;
                slots += PlanSlots(pawn);
            }
            actingOnlyCache = slots == 0 && CommandState.Current?.ActingCommander != null;
            if (actingOnlyCache)
                slots = Tuning.actingCommanderPlanSlots;
            unitSizeCache = size;
            slotsCache = slots;
        }

        /// <summary>The plan slots this officer's rank provides.</summary>
        public static int PlanSlots(Pawn pawn) => Membership.IsOfficer(pawn) ? Membership.RankInfo(Membership.RankOf(pawn))?.planSlots ?? 0 : 0;

        /// <summary>Who does staff work: officers, and the acting commander while there are none.</summary>
        public static bool CanDoStaffWork(Pawn pawn) => Membership.IsOfficer(pawn) || CommandState.IsActingCommander(pawn);

        private float SizeTerm(PlanDef def, float perMember) => perMember * UnitSize * def.unitSizeScaling;

        /// <summary>Staff hours a day to keep a plan of this type and tier current (more while understrength).</summary>
        public float UpkeepPerDay(PlanDef def, PlanTier tier) =>
            (Tuning.planUpkeepBase + SizeTerm(def, Tuning.planUpkeepPerMember)) * def.upkeepFactor
            * Tuning.planTierUpkeepFactors[(int)tier] * CommandState.PlanUpkeepFactor;

        public float UpkeepPerDay(Plan plan) => UpkeepPerDay(plan.def, plan.tier);

        /// <summary>Staff hours to draft a plan of this type and tier at the current unit size.</summary>
        public float DraftCost(PlanDef def, PlanTier tier) =>
            (Tuning.planDraftBase + SizeTerm(def, Tuning.planDraftPerMember)) * def.draftFactor * Tuning.planTierDraftFactors[(int)tier];

        /// <summary>Staff hours to raise a plan from one tier to a higher one: the difference in draft cost.</summary>
        public float UpgradeCost(PlanDef def, PlanTier from, PlanTier to) => Mathf.Max(0f, DraftCost(def, to) - DraftCost(def, from));

        public bool IsShelved(Plan plan)
        {
            int index = plans.IndexOf(plan);
            return index < 0 || index >= Slots;
        }

        /// <summary>Whether the plan works now: funded (not shelved) and not lapsed.</summary>
        public bool IsInEffect(Plan plan) => plan != null && plan.inEffect && !IsShelved(plan);

        /// <summary>Staff hours a day all funded (non-shelved) plans cost.</summary>
        public float TotalUpkeepPerDay()
        {
            float total = 0f;
            int funded = Mathf.Min(plans.Count, Slots);
            for (int i = 0; i < funded; i++)
                total += UpkeepPerDay(plans[i]);
            return total;
        }

        // ---------------- lookups ----------------

        /// <summary>The active plan of this type (for operation orders, the first one).</summary>
        public Plan ActivePlan(PlanDef def)
        {
            for (int i = 0; i < plans.Count; i++)
                if (plans[i].def == def)
                    return plans[i];
            return null;
        }

        /// <summary>The active or reserve plan of this type (and contract, for an operation order), if any.</summary>
        public Plan Existing(PlanDef def, Quest quest)
        {
            for (int i = 0; i < plans.Count; i++)
                if (plans[i].Matches(def, quest))
                    return plans[i];
            return reserve != null && reserve.Matches(def, quest) ? reserve : null;
        }

        /// <summary>A plan with this effect hediff that reaches this pawn now, if any.</summary>
        public Plan PlanFor(HediffDef hediff, Pawn pawn)
        {
            for (int i = 0; i < plans.Count; i++)
                if (plans[i].def.hediff == hediff && Applies(plans[i], pawn))
                    return plans[i];
            return null;
        }

        // ---------------- staff work ----------------

        private bool AnyFundedBelow(float share)
        {
            int funded = Mathf.Min(plans.Count, Slots);
            for (int i = 0; i < funded; i++)
                if (plans[i].ReadinessPercent < share)
                    return true;
            return false;
        }

        /// <summary>Staff work is offered: a funded plan's buffer is below the threshold, or a draft is under way.</summary>
        public bool WantsStaffWork => draft != null || AnyFundedBelow(Tuning.staffWorkWantedBelow);

        /// <summary>A running staff job keeps going until every funded buffer is full and nothing is being drafted.</summary>
        public bool HasStaffWork => draft != null || AnyFundedBelow(0.999f);

        /// <summary>
        /// Puts staff hours to work: the funded plans in priority order up to their buffers, then the draft.
        /// </summary>
        public void AddStaffHours(Pawn worker, float hours)
        {
            if (hours <= 0f)
                return;
            RecordHistory(worker, hours);
            float left = hours;
            int funded = Mathf.Min(plans.Count, Slots);
            for (int i = 0; i < funded && left > 0f; i++)
            {
                Plan plan = plans[i];
                float upkeep = UpkeepPerDay(plan);
                float need = (plan.def.BufferDays - plan.readinessDays) * upkeep;
                if (need <= 0f)
                    continue;
                float give = Mathf.Min(need, left);
                plan.readinessDays += give / upkeep;
                left -= give;
                UpdateEffect(plan);
            }
            if (left <= 0f || draft == null)
                return;
            draft.progress += left;
            if (draft.progress >= draft.cost)
                FinishDraft();
        }

        private void FinishDraft()
        {
            PlanDraft done = draft;
            draft = null;
            if (done.upgrade)
            {
                Plan target = Existing(done.def, done.quest);
                if (target == null)
                    return;
                target.tier = done.tier;
                ApplyHediffs();
                Messages.Message("PMC_PlanUpgraded".Translate(target.Label.Named("PLAN"), target.tier.Label().Named("TIER")), MessageTypeDefOf.PositiveEvent);
                return;
            }
            var plan = new Plan
            {
                def = done.def,
                quest = done.quest,
                tier = done.tier,
                readinessDays = done.def.BufferDays,
                inEffect = true
            };
            if (plans.Count < Slots)
            {
                plans.Add(plan);
                ApplyHediffs();
                Messages.Message("PMC_PlanStarted".Translate(plan.Label.Named("PLAN"), plan.tier.Label().Named("TIER")), MessageTypeDefOf.PositiveEvent);
            }
            else
            {
                reserve = plan;
                Messages.Message("PMC_PlanReserved".Translate(plan.Label.Named("PLAN"), plan.tier.Label().Named("TIER")), MessageTypeDefOf.NeutralEvent);
            }
        }

        /// <summary>Switches a plan in or out of effect, with the 0 / return-threshold hysteresis.</summary>
        private static void UpdateEffect(Plan plan)
        {
            if (plan.readinessDays <= 0f)
            {
                plan.readinessDays = 0f;
                if (plan.inEffect)
                {
                    plan.inEffect = false;
                    if (Verse.Current.ProgramState == ProgramState.Playing)
                        Messages.Message("PMC_PlanLapsedMessage".Translate(plan.Label.Named("PLAN")), MessageTypeDefOf.NegativeEvent, historical: false);
                }
            }
            else if (!plan.inEffect && plan.readinessDays >= Mathf.Min(Tuning.planReturnDays, plan.def.BufferDays))
            {
                plan.inEffect = true;
            }
        }

        // ---------------- player actions ----------------

        /// <summary>
        /// Why this plan can't be drafted at this tier now, or Accepted. With an active or reserve plan of the type
        /// (and contract), a higher tier is an upgrade.
        /// </summary>
        public AcceptanceReport CanDraft(PlanDef def, PlanTier tier = PlanTier.Basic, Quest quest = null)
        {
            if (def.boundToContract)
            {
                if (quest == null)
                    return OperationOrder.EligibleQuests().Any() ? true : (AcceptanceReport)"PMC_PlanNoContract".Translate();
                if (!OperationOrder.Eligible(quest))
                    return "PMC_PlanNoContract".Translate();
            }
            else
            {
                quest = null;
            }
            if (tier > PlanTier.Basic && ActingCommandOnly)
                return "PMC_PlanActingBasicOnly".Translate();
            if (draft != null && draft.Matches(def, tier, quest))
                return "PMC_PlanAlreadyDrafting".Translate();
            Plan existing = Existing(def, quest);
            if (existing != null)
                return tier > existing.tier ? true : (AcceptanceReport)"PMC_PlanAlreadyActive".Translate();
            if (reserve != null)
                return "PMC_PlanReserveFull".Translate();
            return true;
        }

        /// <summary>
        /// Starts (or resumes) a draft, or an upgrade of the existing plan. A draft in progress is set aside with its
        /// progress, replacing any older set-aside draft. The cost is locked at the unit size when a draft first starts.
        /// </summary>
        public void StartDraft(PlanDef def, PlanTier tier = PlanTier.Basic, Quest quest = null)
        {
            if (!def.boundToContract)
                quest = null;
            else if (quest == null)
                return;
            if (!CanDraft(def, tier, quest).Accepted)
                return;
            Plan existing = Existing(def, quest);
            bool upgrade = existing != null;
            PlanDraft resumed = suspended != null && suspended.Matches(def, tier, quest) && suspended.upgrade == upgrade
                && (!upgrade || suspended.fromTier == existing.tier) ? suspended : null;
            if (draft != null)
                suspended = draft;
            else if (resumed != null)
                suspended = null;
            draft = resumed ?? new PlanDraft
            {
                def = def,
                quest = quest,
                tier = tier,
                upgrade = upgrade,
                fromTier = upgrade ? existing.tier : PlanTier.Basic,
                cost = upgrade ? UpgradeCost(def, existing.tier, tier) : DraftCost(def, tier)
            };
        }

        /// <summary>Stops the draft; its progress is kept until another draft starts.</summary>
        public void CancelDraft()
        {
            if (draft == null)
                return;
            suspended = draft;
            draft = null;
        }

        /// <summary>Drops a plan to a lower tier at once, with no refund. Any upgrade under way for it is dropped too.</summary>
        public void Downgrade(Plan plan, PlanTier tier)
        {
            if (plan == null || tier >= plan.tier)
                return;
            plan.tier = tier;
            if (draft != null && draft.upgrade && draft.Matches(plan.def, plan.quest))
                draft = null;
            if (suspended != null && suspended.upgrade && suspended.Matches(plan.def, plan.quest))
                suspended = null;
            ApplyHediffs();
            Messages.Message("PMC_PlanDowngraded".Translate(plan.Label.Named("PLAN"), tier.Label().Named("TIER")), MessageTypeDefOf.NeutralEvent, historical: false);
        }

        public void CancelPlan(Plan plan) => End(plan, "PMC_PlanEnded_Cancelled");

        public void Move(int from, int to)
        {
            if (from < 0 || from >= plans.Count || from == to)
                return;
            Plan plan = plans[from];
            plans.RemoveAt(from);
            plans.Insert(Mathf.Clamp(to, 0, plans.Count), plan);
            ApplyHediffs();
        }

        /// <summary>Swaps the reserve plan in at the place of an active plan, which is dropped.</summary>
        public void SwapReserve(Plan replaced)
        {
            int index = plans.IndexOf(replaced);
            if (reserve == null || index < 0)
                return;
            plans[index] = reserve;
            reserve = null;
            RemoveHediffs(replaced.def.hediff);
            ApplyHediffs();
            Messages.Message("PMC_PlanSwapped".Translate(plans[index].Label.Named("PLAN"), replaced.Label.Named("OLD")), MessageTypeDefOf.NeutralEvent, historical: false);
        }

        public void DiscardReserve() => reserve = null;

        /// <summary>Puts a full plan at the top of the list without drafting it (tests, debug).</summary>
        public Plan AddActiveForTest(PlanDef def, PlanTier tier, Quest quest = null)
        {
            var plan = new Plan { def = def, tier = tier, quest = quest, readinessDays = def.BufferDays, inEffect = true };
            plans.Insert(0, plan);
            ApplyHediffs();
            return plan;
        }

        /// <summary>Ends every plan and draft (tests).</summary>
        public void ClearForTest()
        {
            foreach (Plan plan in plans.ToList())
                End(plan, null);
            draft = suspended = null;
            reserve = null;
        }

        public void End(Plan plan, string reasonKey)
        {
            if (!plans.Remove(plan))
                return;
            RemoveHediffs(plan.def.hediff);
            ApplyHediffs();
            if (reasonKey != null)
                Messages.Message(reasonKey.Translate(plan.Label.Named("PLAN")), MessageTypeDefOf.NeutralEvent, historical: false);
        }

        // ---------------- upkeep ----------------

        public void Upkeep()
        {
            Recount();
            const float drain = UpkeepInterval / (float)GenDate.TicksPerDay;
            for (int i = plans.Count - 1; i >= 0; i--)
            {
                Plan plan = plans[i];
                if (plan.def.boundToContract && plan.quest?.State != QuestState.Ongoing)
                {
                    End(plan, "PMC_PlanEnded_ContractOver");
                    continue;
                }
                // An operation order's contract gains targets as it runs (raids, spawned sites).
                plan.RefreshContractMaps();
                plan.readinessDays -= drain;
                UpdateEffect(plan);
            }
            if (reserve != null && reserve.def.boundToContract && reserve.quest?.State != QuestState.Ongoing)
                reserve = null;
            if (!DraftStillValid(draft))
                draft = null;
            if (!DraftStillValid(suspended))
                suspended = null;
            if (reserve != null && plans.Count < Slots)
            {
                plans.Add(reserve);
                Messages.Message("PMC_PlanStarted".Translate(reserve.Label.Named("PLAN"), reserve.tier.Label().Named("TIER")), MessageTypeDefOf.PositiveEvent);
                reserve = null;
            }
            NoteShelved();
            ApplyHediffs();
        }

        /// <summary>A draft whose contract is over, or an upgrade whose plan is gone or changed tier, is dropped.</summary>
        private bool DraftStillValid(PlanDraft d)
        {
            if (d == null)
                return true;
            if (d.def.boundToContract && !OperationOrder.Eligible(d.quest))
                return false;
            if (d.upgrade)
            {
                Plan target = Existing(d.def, d.quest);
                return target != null && target.tier == d.fromTier;
            }
            return true;
        }

        /// <summary>Names each plan newly pushed past the slot line.</summary>
        private void NoteShelved()
        {
            var shelved = new HashSet<Plan>();
            for (int i = Slots; i < plans.Count; i++)
                shelved.Add(plans[i]);
            if (lastShelved != null && Verse.Current.ProgramState == ProgramState.Playing)
            {
                foreach (Plan plan in shelved)
                {
                    if (!lastShelved.Contains(plan))
                        Messages.Message("PMC_PlanShelved".Translate(plan.Label.Named("PLAN")), MessageTypeDefOf.NegativeEvent, historical: false);
                }
            }
            lastShelved = shelved;
        }

        /// <summary>Whether this plan's effect reaches this pawn now.</summary>
        public static bool Applies(Plan plan, Pawn pawn)
        {
            if (plan == null || !plan.inEffect || !Membership.IsMember(pawn) || pawn.Dead)
                return false;
            PlanManager manager = Current;
            if (manager != null && manager.plans.Contains(plan) && manager.IsShelved(plan))
                return false;
            if (plan.def.boundToContract)
                return pawn.MapHeld?.Parent != null && plan.ContractMaps.Contains(pawn.MapHeld.Parent);
            return !plan.def.homeMapOnly || pawn.MapHeld?.IsPlayerHome == true;
        }

        /// <summary>
        /// Adds missing plan hediffs and sets each one's severity to its plan's tier. Each hediff removes itself when
        /// it stops applying (HediffComp_PlanEffect).
        /// </summary>
        private void ApplyHediffs()
        {
            if (plans.Count == 0)
                return;
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction;
            for (int p = 0; p < pawns.Count; p++)
            {
                Pawn pawn = pawns[p];
                if (pawn.health == null || !Membership.IsMember(pawn))
                    continue;
                for (int i = 0; i < plans.Count; i++)
                {
                    Plan plan = plans[i];
                    if (!Applies(plan, pawn))
                        continue;
                    Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(plan.def.hediff);
                    if (hediff != null)
                    {
                        // Several operation orders share a hediff; the first that reaches the pawn sets it.
                        if (PlanFor(plan.def.hediff, pawn) == plan)
                            hediff.Severity = plan.tier.Severity();
                        continue;
                    }
                    hediff = HediffMaker.MakeHediff(plan.def.hediff, pawn);
                    hediff.Severity = plan.tier.Severity();
                    pawn.health.AddHediff(hediff);
                }
            }
        }

        private static void RemoveHediffs(HediffDef def)
        {
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.ToList())
            {
                Hediff hediff = pawn.health?.hediffSet.GetFirstHediffOfDef(def);
                if (hediff != null)
                    pawn.health.RemoveHediff(hediff);
            }
        }

        // ---------------- history ----------------

        private static int Today => GenDate.DaysPassed;

        private void RecordHistory(Pawn worker, float hours)
        {
            int today = Today;
            StaffHourRecord record = history.Find(r => r.pawn == worker && r.day == today);
            if (record == null)
            {
                history.RemoveAll(r => r.pawn == null || r.day < today - HistoryDays);
                record = new StaffHourRecord { pawn = worker, day = today };
                history.Add(record);
            }
            record.hours += hours;
        }

        /// <summary>The history window in days: the last HistoryDays full days plus today so far, or the game's age if younger.</summary>
        private static float WindowDays
        {
            get
            {
                float today = GenDate.TicksPerDay <= 0 ? 0f : (Find.TickManager.TicksGame % GenDate.TicksPerDay) / (float)GenDate.TicksPerDay;
                float window = HistoryDays + today;
                float age = Find.TickManager.TicksGame / (float)GenDate.TicksPerDay;
                return Mathf.Max(0.25f, Mathf.Min(window, age));
            }
        }

        /// <summary>Staff hours a day over the recent window, for one worker or (null) the whole unit.</summary>
        public float ProducedPerDay(Pawn worker = null)
        {
            int since = Today - HistoryDays;
            float sum = 0f;
            foreach (StaffHourRecord r in history)
            {
                if (r.day >= since && (worker == null || r.pawn == worker))
                    sum += r.hours;
            }
            return sum / WindowDays;
        }

        /// <summary>Everyone who produced staff hours in the recent window.</summary>
        public IEnumerable<Pawn> RecentWorkers()
        {
            int since = Today - HistoryDays;
            return history.Where(r => r.day >= since && r.pawn != null).Select(r => r.pawn).Distinct();
        }

        // ---------------- unit-wide modifiers ----------------

        private static float Product(System.Func<PlanTierEffects, float> factor)
        {
            PlanManager manager = Current;
            if (manager == null)
                return 1f;
            float result = 1f;
            foreach (Plan plan in manager.plans)
            {
                if (manager.IsInEffect(plan))
                    result *= factor(plan.Effects);
            }
            return result;
        }

        private static float Sum(System.Func<PlanTierEffects, float> offset)
        {
            PlanManager manager = Current;
            if (manager == null)
                return 0f;
            float result = 0f;
            foreach (Plan plan in manager.plans)
            {
                if (manager.IsInEffect(plan))
                    result += offset(plan.Effects);
            }
            return result;
        }

        public static void ApplyDrillGain(ref float factor) => factor *= Product(e => e.drillGainFactor);

        public static void ApplyDrillDrain(ref float factor) => factor *= Product(e => e.drillDrainFactor);

        public static float SupplyIntervalFactor() => Product(e => e.supplyIntervalFactor);

        /// <summary>
        /// The entitlement entries reshaped by every plan in effect that changes supply (the tier's supplyFactors and
        /// supplyExtras), as new entries. Null when no such plan is in effect, so callers can use the cached lines.
        /// </summary>
        public static List<SupplyEntry> ApplySupplyPlans(List<SupplyEntry> entries)
        {
            PlanManager manager = Current;
            if (manager == null)
                return null;
            List<SupplyEntry> result = null;
            foreach (Plan plan in manager.plans)
            {
                PlanTierEffects effects = plan.Effects;
                if (!effects.ChangesSupply || !manager.IsInEffect(plan))
                    continue;
                if (result == null)
                    result = entries.Select(e => new SupplyEntry { thing = e.thing, stuff = e.stuff, perMember = e.perMember }).ToList();
                if (effects.supplyFactors != null)
                {
                    foreach (SupplyFactor f in effects.supplyFactors)
                    {
                        foreach (SupplyEntry e in result)
                        {
                            if (e.thing == f.thing)
                                e.perMember *= f.factor;
                        }
                    }
                }
                if (effects.supplyExtras != null)
                {
                    foreach (SupplyEntry extra in effects.supplyExtras)
                        result.Add(new SupplyEntry { thing = extra.thing, stuff = extra.stuff, perMember = extra.perMember });
                }
            }
            return result;
        }

        public static float StandingShortfallFactor() => Product(e => e.standingShortfallFactor);

        public static float BadIntelChanceFactor() => Product(e => e.badIntelChanceFactor);

        public static float FobWarningDaysOffset() => Sum(e => e.fobWarningDaysOffset);

        public static float IntelDropFactor() => Product(e => e.intelDropFactor);

        public static float RecruitIntervalFactor() => Product(e => e.recruitIntervalFactor);

        public static int RecruitMaxSkillOffset() => Mathf.RoundToInt(Sum(e => e.recruitMaxSkillOffset));

        /// <summary>A member's recreation gain factor from plans that reach them.</summary>
        public static float JoyGainFactor(Pawn pawn)
        {
            PlanManager manager = Current;
            if (manager == null)
                return 1f;
            float result = 1f;
            foreach (Plan plan in manager.plans)
            {
                float factor = plan.Effects.joyGainFactor;
                if (factor != 1f && Applies(plan, pawn))
                    result *= factor;
            }
            return result;
        }

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
                history.RemoveAll(r => !PMCGameComponent.WillBeSavedAsReference(r.pawn));
            Scribe_Collections.Look(ref plans, "plans", LookMode.Deep);
            Scribe_Deep.Look(ref draft, "draft");
            Scribe_Deep.Look(ref suspended, "suspended");
            Scribe_Deep.Look(ref reserve, "reserve");
            Scribe_Collections.Look(ref history, "history", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (plans == null)
                    plans = new List<Plan>();
                plans.RemoveAll(p => p?.def == null);
                if (history == null)
                    history = new List<StaffHourRecord>();
                history.RemoveAll(r => r?.pawn == null);
                if (draft?.def == null)
                    draft = null;
                if (suspended?.def == null)
                    suspended = null;
                if (reserve?.def == null)
                    reserve = null;
                slotsCache = unitSizeCache = -1;
                lastShelved = null;
            }
        }
    }

    /// <summary>Staff hours one worker produced on one day.</summary>
    public class StaffHourRecord : IExposable
    {
        public Pawn pawn;
        public int day;
        public float hours;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref day, "day");
            Scribe_Values.Look(ref hours, "hours");
        }
    }
}
