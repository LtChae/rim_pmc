using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// The Plans sub-tab: the staff-hour summary, the active plans in priority order (drag or arrows to reorder,
    /// slot line, shelved below), the current draft and reserve, and the plan catalog.
    /// </summary>
    public class UnitTab_Plans
    {
        private const float SummaryHeight = 58f;
        private const float Gap = 12f;
        private const float CardPadding = 8f;

        private Vector2 leftScroll;
        private Vector2 catalogScroll;
        private float leftHeight = 400f;
        private float catalogHeight = 600f;
        private int reorderGroup = -1;

        public void Draw(Rect rect)
        {
            PlanManager manager = PlanManager.Current;
            DrawSummary(new Rect(rect.x, rect.y, rect.width, SummaryHeight), manager);
            Rect lower = rect;
            lower.yMin += SummaryHeight + Gap;
            float leftWidth = Mathf.Floor(lower.width * 0.54f);
            DrawLeft(new Rect(lower.x, lower.y, leftWidth, lower.height), manager);
            DrawCatalog(new Rect(lower.x + leftWidth + Gap, lower.y, lower.width - leftWidth - Gap, lower.height), manager);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        // ---------------- summary ----------------

        private static void DrawSummary(Rect rect, PlanManager manager)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(6f);
            float produced = manager.ProducedPerDay();
            float upkeep = manager.TotalUpkeepPerDay();
            int funded = Mathf.Min(manager.ActivePlans.Count, manager.Slots);
            Text.Font = GameFont.Small;
            float col = inner.width / 4f;
            var line1 = new Rect(inner.x, inner.y, col, 22f);
            Widgets.Label(line1, "PMC_PlansProduced".Translate(produced.ToString("0.0")));
            TooltipHandler.TipRegion(line1, () => ProducedTip(manager), 931100);
            var upkeepRect = new Rect(inner.x + col, inner.y, col, 22f);
            Widgets.Label(upkeepRect, "PMC_PlansUpkeep".Translate(upkeep.ToString("0.0")));
            TooltipHandler.TipRegion(upkeepRect, () => UpkeepTip(manager), 931101);
            float spare = produced - upkeep;
            GUI.color = spare < 0f ? UnitTabUI.Lapsed : Color.white;
            Widgets.Label(new Rect(inner.x + col * 2f, inner.y, col, 22f), "PMC_PlansSpare".Translate(spare.ToString("0.0")));
            GUI.color = Color.white;
            var slotsRect = new Rect(inner.x + col * 3f, inner.y, col, 22f);
            Widgets.Label(slotsRect, "PMC_PlansSlots".Translate(funded, manager.Slots));
            TooltipHandler.TipRegion(slotsRect, "PMC_PlansSlotsTip".Translate());

            GUI.color = UnitTabUI.Heading;
            Widgets.Label(new Rect(inner.x, inner.y + 24f, inner.width, 22f), "PMC_PlansUnitSize".Translate(manager.UnitSize.Named("SIZE"),
                manager.UpkeepPerDay(PMC_DefOf.PMC_DefensivePosture, PlanTier.Basic).ToString("0.0").Named("UPKEEP"),
                manager.DraftCost(PMC_DefOf.PMC_DefensivePosture, PlanTier.Basic).ToString("0.#").Named("COST")));
            GUI.color = Color.white;
        }

        private static string ProducedTip(PlanManager manager)
        {
            var sb = new StringBuilder("PMC_PlansProducedTip".Translate().Resolve());
            sb.AppendLine();
            bool any = false;
            foreach (Pawn worker in manager.RecentWorkers().OrderByDescending(p => manager.ProducedPerDay(p)))
            {
                sb.AppendLine();
                sb.Append("  - " + worker.LabelShortCap + ": " + UnitTabUI.PerDay(manager.ProducedPerDay(worker)));
                any = true;
            }
            if (!any)
                sb.AppendInNewLine("  " + "PMC_PlansNoWorkers".Translate());
            return sb.ToString();
        }

        private static string UpkeepTip(PlanManager manager)
        {
            var sb = new StringBuilder("PMC_PlansUpkeepTip".Translate().Resolve());
            sb.AppendLine();
            int funded = Mathf.Min(manager.ActivePlans.Count, manager.Slots);
            for (int i = 0; i < funded; i++)
            {
                Plan plan = manager.ActivePlans[i];
                sb.AppendLine();
                sb.Append("  - " + plan.Label + " (" + plan.tier.Label() + "): " + UnitTabUI.PerDay(manager.UpkeepPerDay(plan)));
            }
            return sb.ToString();
        }

        // ---------------- active plans, draft, reserve ----------------

        private void DrawLeft(Rect rect, PlanManager manager)
        {
            var view = new Rect(0f, 0f, rect.width - 16f, leftHeight);
            Widgets.BeginScrollView(rect, ref leftScroll, view);
            float curY = 0f;
            UnitTabUI.SectionHeading(view, ref curY, "PMC_PlansActive".Translate());

            List<Plan> plans = manager.ActivePlans;
            if (plans.Count == 0)
            {
                GUI.color = UnitTabUI.Greyed;
                Widgets.Label(new Rect(0f, curY, view.width, 24f), "PMC_PlansNoneActive".Translate());
                GUI.color = Color.white;
                curY += 26f;
            }
            else
            {
                var listRect = new Rect(0f, curY, view.width, plans.Count * UnitTabUI.RowHeight + 12f);
                if (Event.current.type == EventType.Repaint)
                    reorderGroup = ReorderableWidget.NewGroup((from, to) => manager.Move(from, from < to ? to - 1 : to),
                        ReorderableDirection.Vertical, listRect);
                int slots = manager.Slots;
                for (int i = 0; i < plans.Count; i++)
                {
                    if (i == slots)
                        DrawSlotLine(view, ref curY);
                    var row = new Rect(0f, curY, view.width, UnitTabUI.RowHeight);
                    ReorderableWidget.Reorderable(reorderGroup, row);
                    DrawPlanRow(row, manager, plans[i], i);
                    curY += UnitTabUI.RowHeight;
                }
                if (plans.Count <= slots && slots > 0)
                    DrawSlotLine(view, ref curY);
            }

            curY += 8f;
            DrawDraft(view, ref curY, manager);
            DrawReserve(view, ref curY, manager);
            leftHeight = Mathf.Max(curY + 10f, rect.height - 4f);
            Widgets.EndScrollView();
        }

        private static void DrawSlotLine(Rect view, ref float curY)
        {
            Widgets.DrawLineHorizontal(0f, curY + 5f, view.width, new Color(0.9f, 0.7f, 0.3f, 0.6f));
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.9f, 0.7f, 0.3f, 0.8f);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(0f, curY + 4f, view.width, 16f), "PMC_PlansSlotLine".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            curY += 18f;
        }

        private static void DrawPlanRow(Rect row, PlanManager manager, Plan plan, int index)
        {
            bool shelved = manager.IsShelved(plan);
            if (index % 2 == 1)
                Widgets.DrawLightHighlight(row);
            Widgets.DrawHighlightIfMouseover(row);
            float x = row.x;
            float midY = row.y + (row.height - 24f) / 2f;

            if (index > 0 && Widgets.ButtonImage(new Rect(x, midY, 24f, 24f), TexButton.ReorderUp, tooltip: "PMC_PlansMoveUp".Translate()))
                manager.Move(index, index - 1);
            x += 24f;
            if (index < manager.ActivePlans.Count - 1 && Widgets.ButtonImage(new Rect(x, midY, 24f, 24f), TexButton.ReorderDown, tooltip: "PMC_PlansMoveDown".Translate()))
                manager.Move(index, index + 1);
            x += 28f;

            Color tint = shelved ? UnitTabUI.Greyed : Color.white;
            float right = row.xMax;
            if (Widgets.ButtonImage(new Rect(right - 24f, midY, 24f, 24f), TexButton.Delete, tooltip: "PMC_PlansCancel".Translate()))
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("PMC_PlansCancelConfirm".Translate(plan.Label.Named("PLAN")),
                    () => manager.CancelPlan(plan), destructive: true));
            }
            right -= 30f;

            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = tint;
            float upkeepW = 70f, tierW = 104f, readyW = 60f, barW = 90f;
            float labelW = right - x - upkeepW - tierW - readyW - barW - 12f;
            Widgets.Label(new Rect(x, row.y, labelW, row.height), plan.Label.Truncate(labelW));
            x += labelW + 4f;

            bool lapsed = !plan.inEffect;
            UnitTabUI.Bar(new Rect(x, row.y + 8f, barW, row.height - 16f), plan.ReadinessPercent, lapsed ? UnitTabUI.BarFillLapsed : UnitTabUI.BarFill);
            x += barW + 4f;

            Text.Font = GameFont.Tiny;
            if (lapsed || shelved)
                GUI.color = shelved ? UnitTabUI.Greyed : UnitTabUI.Lapsed;
            string state = shelved ? "PMC_PlanStateShelved".Translate().Resolve() : lapsed ? "PMC_PlanStateLapsed".Translate().Resolve()
                : UnitTabUI.Days(plan.readinessDays);
            Widgets.Label(new Rect(x, row.y, readyW, row.height), state);
            x += readyW;
            GUI.color = Color.white;
            var tierRect = new Rect(x, row.y + 3f, tierW - 4f, row.height - 6f);
            if (Widgets.ButtonText(tierRect, plan.tier.LabelCap() + "..."))
                TierMenu(manager, plan.def, plan.quest);
            TooltipHandler.TipRegion(tierRect, "PMC_PlansTierButtonTip".Translate());
            x += tierW;
            GUI.color = tint;
            Widgets.Label(new Rect(x, row.y, upkeepW, row.height), shelved ? "-" : UnitTabUI.PerDay(manager.UpkeepPerDay(plan)));
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;

            TooltipHandler.TipRegion(row, () => PlanRowTip(manager, plan), plan.GetHashCode());
        }

        /// <summary>
        /// The tiers for a plan type: draft a new plan at one, upgrade the existing plan (for the cost difference), or
        /// downgrade it at once.
        /// </summary>
        private static void TierMenu(PlanManager manager, PlanDef def, Quest quest)
        {
            var options = new List<FloatMenuOption>();
            Plan existing = manager.Existing(def, quest);
            foreach (PlanTier tier in PlanTierUtility.All())
            {
                if (existing != null && tier <= existing.tier)
                    continue;
                float cost = existing != null ? manager.UpgradeCost(def, existing.tier, tier) : manager.DraftCost(def, tier);
                string label = (existing != null ? "PMC_PlansTierUpgrade" : "PMC_PlansTierDraft").Translate(tier.LabelCap().Named("TIER"),
                    cost.ToString("0.#").Named("COST"), UnitTabUI.PerDay(manager.UpkeepPerDay(def, tier)).Named("UPKEEP")).Resolve();
                PlanDraft suspended = manager.SuspendedDraft;
                if (suspended != null && suspended.Matches(def, tier, quest) && suspended.upgrade == (existing != null))
                    label += " (" + "PMC_PlansCardResume".Translate() + ")";
                AcceptanceReport report = manager.CanDraft(def, tier, quest);
                options.Add(report.Accepted
                    ? new FloatMenuOption(label, () => manager.StartDraft(def, tier, quest))
                    : new FloatMenuOption(label + " (" + report.Reason + ")", null));
            }
            if (existing != null)
            {
                foreach (PlanTier tier in PlanTierUtility.All())
                {
                    if (tier >= existing.tier)
                        continue;
                    options.Add(new FloatMenuOption("PMC_PlansTierDowngrade".Translate(tier.LabelCap().Named("TIER"),
                        UnitTabUI.PerDay(manager.UpkeepPerDay(def, tier)).Named("UPKEEP")), () => manager.Downgrade(existing, tier)));
                }
            }
            if (options.Count == 0)
                options.Add(new FloatMenuOption("PMC_PlansTierNone".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static string PlanRowTip(PlanManager manager, Plan plan)
        {
            var sb = new StringBuilder();
            sb.AppendLine(plan.Label);
            sb.AppendLine();
            sb.AppendLine("PMC_PlansTipReadiness".Translate(plan.readinessDays.ToString("0.0"), plan.def.BufferDays.ToString("0.#")));
            if (manager.IsShelved(plan))
                sb.AppendLine("PMC_PlansTipShelved".Translate());
            else if (!plan.inEffect)
                sb.AppendLine("PMC_PlansTipLapsed".Translate(Mathf.Min(PlanManager.Tuning.planReturnDays, plan.def.BufferDays).ToString("0.0")));
            if (CommandState.PlanUpkeepFactor > 1f)
                sb.AppendLine("PMC_PlansTipUnderstrength".Translate(CommandState.PlanUpkeepFactor.ToStringPercent("0")));
            sb.AppendLine();
            sb.Append(PlanEffects.Describe(plan.def, plan.tier));
            sb.AppendLine();
            sb.AppendLine();
            sb.Append("PMC_PlansTipDrag".Translate());
            return sb.ToString();
        }

        private static void DrawDraft(Rect view, ref float curY, PlanManager manager)
        {
            UnitTabUI.SectionHeading(view, ref curY, "PMC_PlansDrafting".Translate());
            PlanDraft draft = manager.Draft;
            if (draft == null)
            {
                GUI.color = UnitTabUI.Greyed;
                Widgets.Label(new Rect(0f, curY, view.width, 24f), "PMC_PlansNoDraft".Translate());
                GUI.color = Color.white;
                curY += 26f;
            }
            else
            {
                var row = new Rect(0f, curY, view.width, UnitTabUI.RowHeight);
                float labelW = 190f;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(row.x, row.y, labelW, row.height), draft.Label.Truncate(labelW));
                UnitTabUI.Bar(new Rect(row.x + labelW + 4f, row.y + 8f, 120f, row.height - 16f), draft.ProgressPercent, UnitTabUI.BarFillDraft);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(row.x + labelW + 130f, row.y, 90f, row.height),
                    "PMC_PlansDraftProgress".Translate(draft.progress.ToString("0"), draft.cost.ToString("0")));
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                if (Widgets.ButtonImage(new Rect(row.xMax - 24f, row.y + 2f, 24f, 24f), TexButton.Delete, tooltip: "PMC_PlansCancelDraft".Translate()))
                    manager.CancelDraft();
                curY += UnitTabUI.RowHeight;

                float spare = manager.ProducedPerDay() - manager.TotalUpkeepPerDay();
                string eta = spare > 0.05f
                    ? "PMC_PlansDraftEta".Translate(((draft.cost - draft.progress) / spare).ToString("0.0")).Resolve()
                    : "PMC_PlansDraftNoSpare".Translate().Resolve();
                Text.Font = GameFont.Tiny;
                GUI.color = UnitTabUI.Heading;
                Widgets.Label(new Rect(0f, curY, view.width, 18f), eta);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                curY += 20f;
            }
            PlanDraft suspended = manager.SuspendedDraft;
            if (suspended != null)
            {
                Text.Font = GameFont.Tiny;
                GUI.color = UnitTabUI.Greyed;
                Widgets.Label(new Rect(0f, curY, view.width, 18f), "PMC_PlansSuspended".Translate(suspended.Label.Named("PLAN"),
                    suspended.progress.ToString("0").Named("DONE"), suspended.cost.ToString("0").Named("COST")));
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                curY += 20f;
            }
            curY += 6f;
        }

        private static void DrawReserve(Rect view, ref float curY, PlanManager manager)
        {
            UnitTabUI.SectionHeading(view, ref curY, "PMC_PlansReserve".Translate());
            Plan reserve = manager.Reserve;
            if (reserve == null)
            {
                GUI.color = UnitTabUI.Greyed;
                Widgets.Label(new Rect(0f, curY, view.width, 24f), "PMC_PlansNoReserve".Translate());
                GUI.color = Color.white;
                curY += 26f;
                return;
            }
            var row = new Rect(0f, curY, view.width, UnitTabUI.RowHeight);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x, row.y, row.width - 220f, row.height),
                reserve.Label + " (" + reserve.tier.Label() + ")");
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonText(new Rect(row.xMax - 210f, row.y + 1f, 120f, 26f), "PMC_PlansSwapIn".Translate()))
            {
                var options = manager.ActivePlans.Select(p => new FloatMenuOption(p.Label, () => manager.SwapReserve(p))).ToList();
                if (options.Count > 0)
                    Find.WindowStack.Add(new FloatMenu(options));
            }
            if (Widgets.ButtonText(new Rect(row.xMax - 84f, row.y + 1f, 84f, 26f), "PMC_PlansDiscard".Translate()))
                manager.DiscardReserve();
            curY += UnitTabUI.RowHeight + 4f;
        }

        // ---------------- catalog ----------------

        private void DrawCatalog(Rect rect, PlanManager manager)
        {
            var view = new Rect(0f, 0f, rect.width - 16f, catalogHeight);
            Widgets.BeginScrollView(rect, ref catalogScroll, view);
            float curY = 0f;
            UnitTabUI.SectionHeading(view, ref curY, "PMC_PlansCatalog".Translate());
            foreach (PlanDef def in DefDatabase<PlanDef>.AllDefsListForReading)
                curY += DrawCard(new Rect(0f, curY, view.width, 0f), manager, def) + 6f;
            catalogHeight = Mathf.Max(curY + 10f, rect.height - 4f);
            Widgets.EndScrollView();
        }

        /// <summary>The card's tier lines: each tier's draft cost, upkeep and effects at the current unit size.</summary>
        private static string TierLines(PlanManager manager, PlanDef def)
        {
            var sb = new StringBuilder();
            foreach (PlanTier tier in PlanTierUtility.All())
            {
                if (sb.Length > 0)
                    sb.AppendLine();
                sb.Append("PMC_PlansCardTier".Translate(tier.LabelCap().Named("TIER"), manager.DraftCost(def, tier).ToString("0.#").Named("COST"),
                    UnitTabUI.PerDay(manager.UpkeepPerDay(def, tier)).Named("UPKEEP")).Resolve() + " " + PlanEffects.EffectList(def, tier));
            }
            string where = PlanEffects.Where(def);
            if (where != null)
                sb.AppendInNewLine(where);
            return sb.ToString();
        }

        /// <summary>Draws one catalog card at rect's top and returns its height.</summary>
        private static float DrawCard(Rect rect, PlanManager manager, PlanDef def)
        {
            float innerW = rect.width - CardPadding * 2f;
            string effects = TierLines(manager, def);
            string costs = "PMC_PlansCardBuffer".Translate(def.BufferDays.ToString("0.#").Named("BUFFER"));
            Text.Font = GameFont.Tiny;
            float descH = Text.CalcHeight(def.description, innerW);
            float effectsH = Text.CalcHeight(effects, innerW);
            float costsH = Text.CalcHeight(costs, innerW - 170f);
            float height = CardPadding + 24f + descH + 4f + effectsH + 4f + Mathf.Max(costsH, 28f) + CardPadding;
            rect.height = height;

            Widgets.DrawOptionBackground(rect, false);
            float x = rect.x + CardPadding, y = rect.y + CardPadding;
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(x, y, innerW, 24f), def.LabelCap);
            y += 24f;
            Text.Font = GameFont.Tiny;
            GUI.color = UnitTabUI.Heading;
            Widgets.Label(new Rect(x, y, innerW, descH), def.description);
            y += descH + 4f;
            GUI.color = UnitTabUI.Good;
            Widgets.Label(new Rect(x, y, innerW, effectsH), effects);
            y += effectsH + 4f;
            GUI.color = Color.white;
            Widgets.Label(new Rect(x, y, innerW - 170f, costsH), costs);
            Text.Font = GameFont.Small;
            DrawCardButton(new Rect(rect.xMax - CardPadding - 160f, y, 160f, 28f), manager, def);
            return height;
        }

        private static void DrawCardButton(Rect rect, PlanManager manager, PlanDef def)
        {
            if (def.boundToContract)
            {
                AcceptanceReport any = manager.CanDraft(def);
                if (!any.Accepted)
                {
                    Widgets.ButtonText(rect, "PMC_PlansCardDraft".Translate(), active: false);
                    TooltipHandler.TipRegion(rect, any.Reason);
                    return;
                }
                if (Widgets.ButtonText(rect, "PMC_PlansCardDraftFor".Translate()))
                {
                    var options = new List<FloatMenuOption>();
                    foreach (Quest quest in OperationOrder.EligibleQuests())
                    {
                        Plan order = manager.Existing(def, quest);
                        string option = quest.name + (order != null ? " (" + order.tier.Label() + ")" : "");
                        options.Add(new FloatMenuOption(option, () => TierMenu(manager, def, quest)));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                return;
            }

            Plan existing = manager.Existing(def, null);
            PlanDraft draft = manager.Draft;
            string label;
            if (existing != null)
                label = (existing == manager.Reserve ? "PMC_PlansCardInReserve" : "PMC_PlansCardActive").Translate(existing.tier.LabelCap().Named("TIER"));
            else if (draft != null && draft.def == def)
                label = "PMC_PlansCardDrafting".Translate(draft.tier.LabelCap().Named("TIER"));
            else if (manager.SuspendedDraft != null && manager.SuspendedDraft.Matches(def, null))
                label = "PMC_PlansCardResume".Translate();
            else
                label = "PMC_PlansCardDraft".Translate();
            if (Widgets.ButtonText(rect, label + "..."))
                TierMenu(manager, def, null);
            if (draft != null && draft.def != def)
                TooltipHandler.TipRegion(rect, "PMC_PlansCardReplacesDraft".Translate(draft.Label.Named("PLAN")));
        }
    }

    /// <summary>Text for what a plan does at a tier: its hediff stage's stats plus the tier's unit-wide modifiers.</summary>
    public static class PlanEffects
    {
        private static string Factor(float factor) => factor.ToStringPercent("0");

        /// <summary>The effects at this tier, comma-separated.</summary>
        public static string EffectList(PlanDef def, PlanTier tier)
        {
            var parts = new List<string>();
            HediffDef hediff = def.hediff;
            if (hediff?.stages != null && hediff.stages.Count > (int)tier)
            {
                HediffStage stage = hediff.stages[(int)tier];
                if (stage.statOffsets != null)
                    parts.AddRange(stage.statOffsets.Select(m => m.stat.LabelCap.Resolve() + " " + m.ValueToStringAsOffset));
                if (stage.statFactors != null)
                    parts.AddRange(stage.statFactors.Select(m => m.stat.LabelCap.Resolve() + " " + m.ToStringAsFactor));
            }
            PlanTierEffects e = def.EffectsAt(tier);
            void Add(float value, string key)
            {
                if (value != 1f)
                    parts.Add(key.Translate(Factor(value)));
            }
            Add(e.drillGainFactor, "PMC_PlanEffectDrillGain");
            Add(e.drillDrainFactor, "PMC_PlanEffectDrillDrain");
            Add(e.supplyIntervalFactor, "PMC_PlanEffectSupplyInterval");
            Add(e.standingShortfallFactor, "PMC_PlanEffectStandingShortfall");
            Add(e.badIntelChanceFactor, "PMC_PlanEffectBadIntel");
            Add(e.intelDropFactor, "PMC_PlanEffectIntelDrop");
            Add(e.recruitIntervalFactor, "PMC_PlanEffectRecruitInterval");
            Add(e.joyGainFactor, "PMC_PlanEffectJoy");
            if (e.fobWarningDaysOffset != 0f)
                parts.Add("PMC_PlanEffectFobWarning".Translate(e.fobWarningDaysOffset.ToString("0.#")));
            if (e.recruitMaxSkillOffset != 0)
                parts.Add("PMC_PlanEffectRecruitSkill".Translate(e.recruitMaxSkillOffset));
            if (e.supplyFactors != null)
            {
                foreach (SupplyFactor f in e.supplyFactors)
                    parts.Add("PMC_PlanEffectSupplyFactor".Translate(f.thing.label.Named("THING"), Factor(f.factor).Named("FACTOR")));
            }
            if (e.supplyExtras != null)
            {
                foreach (SupplyEntry extra in e.supplyExtras)
                    parts.Add("PMC_PlanEffectSupplyExtra".Translate(extra.thing.label.Named("THING"), extra.perMember.ToStringPercent("0").Named("SHARE")));
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "-";
        }

        /// <summary>Where the plan works, if not everywhere.</summary>
        public static string Where(PlanDef def) => def.boundToContract ? "PMC_PlanEffectContractOnly".Translate().Resolve()
            : def.homeMapOnly ? "PMC_PlanEffectHomeOnly".Translate().Resolve() : null;

        public static string Describe(PlanDef def, PlanTier tier)
        {
            string where = Where(def);
            return "PMC_PlanEffectsAt".Translate(tier.LabelCap()).Resolve() + " " + EffectList(def, tier) + (where != null ? " " + where : "");
        }
    }
}
