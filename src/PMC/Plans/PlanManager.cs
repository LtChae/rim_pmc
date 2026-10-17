using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// Active staff plans: one per type, each backed by an officer. Owned and saved by PMCGameComponent.
    /// A plan ends when its backer can no longer back it (dead, captured, no longer an officer, left the colony),
    /// when it expires, or when missed reviews have decayed it to nothing.
    /// </summary>
    public class PlanManager : IExposable
    {
        public const int UpkeepInterval = 250;

        private List<Plan> plans = new List<Plan>();

        public static PlanManager Current => PMCGameComponent.Instance?.Plans;

        public List<Plan> ActivePlans => plans;

        public Plan ActivePlan(PlanDef def)
        {
            for (int i = 0; i < plans.Count; i++)
                if (plans[i].def == def)
                    return plans[i];
            return null;
        }

        public Plan PlanWithHediff(HediffDef hediff)
        {
            for (int i = 0; i < plans.Count; i++)
                if (plans[i].def.hediff == hediff)
                    return plans[i];
            return null;
        }

        public float StrengthOf(PlanDef def) => ActivePlan(def)?.Strength ?? 0f;

        public int PlansBackedBy(Pawn pawn)
        {
            int count = 0;
            for (int i = 0; i < plans.Count; i++)
                if (plans[i].backer == pawn)
                    count++;
            return count;
        }

        public bool AnyReviewWantedBy(Pawn pawn)
        {
            for (int i = 0; i < plans.Count; i++)
                if (plans[i].backer == pawn && plans[i].ReviewWanted)
                    return true;
            return false;
        }

        /// <summary>How many plans this officer's rank lets them back at once.</summary>
        public static int PlanSlots(Pawn pawn) => Membership.IsOfficer(pawn) ? Membership.RankInfo(Membership.RankOf(pawn))?.planSlots ?? 0 : 0;

        public bool HasFreePlanSlot(Pawn pawn) => PlansBackedBy(pawn) < PlanSlots(pawn);

        public Plan Start(PlanDef def, Pawn backer, Quest quest = null)
        {
            int now = Find.TickManager.TicksGame;
            var plan = new Plan
            {
                def = def,
                backer = backer,
                quality = Plan.QualityFor(backer),
                startTick = now,
                endTick = now + (int)(def.durationDays * GenDate.TicksPerDay),
                lastReviewTick = now,
                quest = quest
            };
            Plan old = ActivePlan(def);
            if (old != null)
                plans.Remove(old);
            plans.Add(plan);
            ApplyHediffs();
            Messages.Message("PMC_PlanStarted".Translate(def.LabelCap.Named("PLAN"), backer.Named("PAWN"),
                plan.quality.ToStringPercent("0").Named("QUALITY")), backer, MessageTypeDefOf.PositiveEvent);
            return plan;
        }

        public void Review(Pawn pawn)
        {
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < plans.Count; i++)
            {
                if (plans[i].backer == pawn && plans[i].ReviewWanted)
                    plans[i].lastReviewTick = now;
            }
        }

        public void End(Plan plan, string reasonKey)
        {
            if (!plans.Remove(plan))
                return;
            RemoveHediffs(plan.def.hediff);
            if (reasonKey != null)
                Messages.Message(reasonKey.Translate(plan.def.LabelCap.Named("PLAN"), (plan.backer?.LabelShort ?? "?").Named("PAWN")),
                    MessageTypeDefOf.NeutralEvent, historical: false);
        }

        /// <summary>Why this plan can no longer stand, as a message key, or null if it still stands.</summary>
        private static string EndReason(Plan plan)
        {
            Pawn backer = plan.backer;
            if (backer == null || backer.Dead)
                return "PMC_PlanEnded_BackerLost";
            if (!Membership.IsOfficer(backer))
                return "PMC_PlanEnded_BackerNotOfficer";
            if (!Membership.CountsTowardCapacity(backer))
                return "PMC_PlanEnded_BackerCaptured";
            if (plan.def.boundToContract && plan.quest?.State != QuestState.Ongoing)
                return "PMC_PlanEnded_ContractOver";
            if (plan.Expired)
                return "PMC_PlanEnded_Expired";
            if (plan.Strength <= 0f)
                return "PMC_PlanEnded_Decayed";
            return null;
        }

        public void Upkeep()
        {
            // An operation order's contract gains targets as it runs (raids, spawned sites).
            foreach (Plan plan in plans)
                plan.RefreshContractMaps();
            for (int i = plans.Count - 1; i >= 0; i--)
            {
                string reason = EndReason(plans[i]);
                if (reason != null)
                    End(plans[i], reason);
            }
            ApplyHediffs();
        }

        /// <summary>Whether this plan's effect reaches this pawn now.</summary>
        public static bool Applies(Plan plan, Pawn pawn)
        {
            if (plan == null || !Membership.IsMember(pawn) || pawn.Dead)
                return false;
            if (plan.def.boundToContract)
                return pawn.MapHeld?.Parent != null && plan.ContractMaps.Contains(pawn.MapHeld.Parent);
            return !plan.def.homeMapOnly || pawn.MapHeld?.IsPlayerHome == true;
        }

        /// <summary>Adds missing plan hediffs. Each hediff removes itself when it stops applying (HediffComp_PlanEffect).</summary>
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
                    if (!Applies(plan, pawn) || pawn.health.hediffSet.HasHediff(plan.def.hediff))
                        continue;
                    Hediff hediff = HediffMaker.MakeHediff(plan.def.hediff, pawn);
                    hediff.Severity = Mathf.Max(plan.Strength, 0.001f);
                    pawn.health.AddHediff(hediff);
                }
            }
        }

        private static void RemoveHediffs(HediffDef def)
        {
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction)
            {
                Hediff hediff = pawn.health?.hediffSet.GetFirstHediffOfDef(def);
                if (hediff != null)
                    pawn.health.RemoveHediff(hediff);
            }
        }

        // ---------------- unit-wide modifiers ----------------

        private static float Scaled(float fullFactor, float strength) => Mathf.Lerp(1f, fullFactor, strength);

        public static void ApplyDrillGain(ref float factor)
        {
            PlanManager manager = Current;
            if (manager == null)
                return;
            foreach (Plan plan in manager.plans)
                factor *= Scaled(plan.def.drillGainFactor, plan.Strength);
        }

        public static void ApplyDrillDrain(ref float factor)
        {
            PlanManager manager = Current;
            if (manager == null)
                return;
            foreach (Plan plan in manager.plans)
                factor *= Scaled(plan.def.drillDrainFactor, plan.Strength);
        }

        public static float SupplyIntervalFactor()
        {
            PlanManager manager = Current;
            if (manager == null)
                return 1f;
            float factor = 1f;
            foreach (Plan plan in manager.plans)
                factor *= Scaled(plan.def.supplyIntervalFactor, plan.Strength);
            return factor;
        }

        public void ExposeData()
        {
            Scribe_Collections.Look(ref plans, "plans", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (plans == null)
                    plans = new List<Plan>();
                plans.RemoveAll(p => p?.def == null);
            }
        }
    }
}
