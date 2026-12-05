using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// The Campaign sub-tab (read-only, plus a button to open the mission): the current operation and its target,
    /// the five-stage track as boxes joined by a line that fills with Intel, where Intel comes from, the open
    /// mission, the campaigns won toward Rotating Out, and the history of past campaigns.
    /// </summary>
    public class UnitTab_Campaign
    {
        private const float BoxW = 132f, BoxH = 78f, LastBoxW = 156f, LastBoxH = 96f;
        private const int RebuildFrames = 60;

        private static readonly Color LockedOutline = new Color(1f, 1f, 1f, 0.25f);
        private static readonly Color CurrentOutline = new Color(1f, 1f, 1f, 0.9f);
        private static readonly Color LineDone = new Color(0.85f, 0.85f, 0.85f);
        private static readonly Color LineAhead = new Color(1f, 1f, 1f, 0.3f);

        private Vector2 scroll;
        private float viewHeight = 500f;
        private int builtFrame = -RebuildFrames;
        private readonly Dictionary<Map, int> unanalyzed = new Dictionary<Map, int>();

        private void Rebuild()
        {
            builtFrame = Time.frameCount;
            unanalyzed.Clear();
            foreach (Thing stack in Alert_UnanalyzedIntel.HomeStacks())
            {
                unanalyzed.TryGetValue(stack.Map, out int n);
                unanalyzed[stack.Map] = n + stack.stackCount;
            }
        }

        public void Draw(Rect rect)
        {
            CampaignManager manager = CampaignManager.Current;
            if (manager == null)
                return;
            if (Time.frameCount - builtFrame >= RebuildFrames)
                Rebuild();
            var view = new Rect(0f, 0f, rect.width - 16f, viewHeight);
            Widgets.BeginScrollView(rect, ref scroll, view);
            float curY = 0f;

            DrawHeader(view, ref curY, manager);
            curY += 8f;
            if (manager.InCampaign)
            {
                DrawTrack(view, ref curY, manager);
                curY += 10f;
                DrawStatus(view, ref curY, manager);
            }
            else
            {
                Label(view, ref curY, BetweenText(manager), UnitTabUI.Heading);
                if (manager.Pool > 0)
                    Label(view, ref curY, "PMC_CampaignPoolOnly".Translate(manager.Pool));
                DrawUnanalyzed(view, ref curY, manager);
            }
            curY += 10f;
            DrawHistory(view, ref curY, manager);

            viewHeight = Mathf.Max(curY + 10f, rect.height - 4f);
            Widgets.EndScrollView();
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        // ---------------- header ----------------

        private static void DrawHeader(Rect view, ref float curY, CampaignManager manager)
        {
            CampaignDef def = CampaignManager.Def;
            Text.Font = GameFont.Medium;
            float x = 0f;
            if (manager.InCampaign)
            {
                string op = manager.OperationName ?? "";
                float w = Text.CalcSize(op).x;
                Widgets.Label(new Rect(x, curY, w + 4f, 34f), op);
                x += w + 14f;
                Text.Font = GameFont.Small;
                Faction target = manager.Target;
                Widgets.Label(new Rect(x, curY + 7f, 30f, 24f), "PMC_CampaignVs".Translate());
                x += 28f;
                if (target != null)
                {
                    Widgets.DrawBoxSolid(new Rect(x, curY + 11f, 14f, 14f), target.Color);
                    x += 20f;
                    string name = target.Name + (PMCFaction.IsRival(target) ? " (" + "PMC_CampaignRival".Translate() + ")" : "");
                    Widgets.Label(new Rect(x, curY + 7f, 360f, 24f), name);
                }
                else
                {
                    GUI.color = UnitTabUI.Lapsed;
                    Widgets.Label(new Rect(x, curY + 7f, 360f, 24f), "PMC_CampaignNoTarget".Translate());
                    GUI.color = Color.white;
                }
            }
            else
            {
                Widgets.Label(new Rect(0f, curY, 400f, 34f), "PMC_CampaignNone".Translate());
            }

            // Campaigns won: pips toward Rotating Out.
            Text.Font = GameFont.Small;
            int needed = def.campaignsToRotate;
            float pip = 14f, gap = 4f;
            string wonLabel = "PMC_CampaignsWon".Translate();
            string after = RotationText(manager);
            float afterW = Text.CalcSize(after).x;
            float right = view.width;
            Widgets.Label(new Rect(right - afterW, curY + 7f, afterW + 2f, 24f), after);
            right -= afterW + 10f;
            for (int i = needed - 1; i >= 0; i--)
            {
                right -= pip;
                var box = new Rect(right, curY + 11f, pip, pip);
                if (i < manager.Wins)
                    Widgets.DrawBoxSolid(box, UnitTabUI.Good);
                else
                {
                    GUI.color = LockedOutline;
                    Widgets.DrawBox(box);
                    GUI.color = Color.white;
                }
                right -= gap;
            }
            float labelW = Text.CalcSize(wonLabel).x;
            Widgets.Label(new Rect(right - labelW - 4f, curY + 7f, labelW + 2f, 24f), wonLabel);
            curY += 38f;
        }

        private static string RotationText(CampaignManager manager)
        {
            CampaignDef def = CampaignManager.Def;
            if (manager.Wins < def.campaignsToRotate)
                return "PMC_CampaignRotateIn".Translate(def.campaignsToRotate - manager.Wins);
            if (manager.RotationOffer != null)
                return "PMC_CampaignRotateOffered".Translate();
            if (manager.NextRotationTick > 0)
                return "PMC_CampaignRotateAgain".Translate(Mathf.Max(0f, (manager.NextRotationTick - Find.TickManager.TicksGame) / (float)GenDate.TicksPerDay).ToString("0"));
            return "PMC_CampaignRotateOffered".Translate();
        }

        private static string BetweenText(CampaignManager manager)
        {
            int ticks = Mathf.Max(0, manager.NextOpenTick - Find.TickManager.TicksGame);
            string days = (ticks / (float)GenDate.TicksPerDay).ToString("0.#");
            switch (manager.Phase)
            {
                case CampaignPhase.NotStarted:
                    return manager.NextOpenTick > 0 ? "PMC_CampaignFirstIn".Translate(days) : "PMC_CampaignFirstSoon".Translate();
                case CampaignPhase.AwaitingRotation:
                    return "PMC_CampaignAwaitingRotation".Translate();
                case CampaignPhase.AwaitingRedeploy:
                    return "PMC_CampaignRedeploying".Translate();
                default:
                    return "PMC_CampaignStandingDown".Translate(days);
            }
        }

        // ---------------- the track ----------------

        private static void DrawTrack(Rect view, ref float curY, CampaignManager manager)
        {
            int count = manager.Stages.Count;
            if (count == 0)
                return;
            float total = BoxW * (count - 1) + LastBoxW;
            float gap = Mathf.Max(24f, (view.width - total - 20f) / Mathf.Max(1, count - 1));
            float midY = curY + LastBoxH / 2f;
            float x = 10f;
            var boxes = new List<Rect>();
            for (int i = 0; i < count; i++)
            {
                bool last = i == count - 1;
                float w = last ? LastBoxW : BoxW, h = last ? LastBoxH : BoxH;
                boxes.Add(new Rect(x, midY - h / 2f, w, h));
                x += w + gap;
            }

            // Lines first, boxes over them.
            for (int i = 0; i < count - 1; i++)
            {
                Rect a = boxes[i], b = boxes[i + 1];
                float x0 = a.xMax, x1 = b.x;
                int next = i + 1;
                if (next < manager.Stage || next == manager.Stage && (manager.StageUnlocked || manager.Mission != null))
                    Widgets.DrawLine(new Vector2(x0, midY), new Vector2(x1, midY), LineDone, 3f);
                else if (next == manager.Stage)
                    ProgressLine(new Rect(x0, midY - 4f, x1 - x0, 8f), manager.Pool, manager.CurrentCost);
                else
                    Dotted(x0, x1, midY);
            }
            for (int i = 0; i < count; i++)
                DrawBox(boxes[i], i, manager);
            curY += LastBoxH + 22f;
        }

        private static void ProgressLine(Rect rect, int pool, int cost)
        {
            UnitTabUI.Bar(rect, cost > 0 ? pool / (float)cost : 1f, UnitTabUI.BarFill);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(new Rect(rect.x, rect.yMax + 2f, rect.width, 18f), Mathf.Min(pool, cost) + " / " + cost);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        private static void Dotted(float x0, float x1, float y)
        {
            for (float x = x0 + 3f; x < x1 - 3f; x += 9f)
                Widgets.DrawBoxSolid(new Rect(x, y - 1f, 4f, 3f), LineAhead);
        }

        private static void DrawBox(Rect box, int index, CampaignManager manager)
        {
            Faction target = manager.Target;
            bool won = index < manager.Stage;
            bool current = index == manager.Stage;
            Widgets.DrawBoxSolid(box, new Color(0.1f, 0.1f, 0.1f));
            if (won)
            {
                Color fill = target?.Color ?? UnitTabUI.Good;
                fill.a = 0.45f;
                Widgets.DrawBoxSolid(box, fill);
            }
            GUI.color = current ? CurrentOutline : won ? LineDone : LockedOutline;
            Widgets.DrawBox(box, current ? 2 : 1);
            GUI.color = Color.white;

            Rect inner = box.ContractedBy(6f);
            bool last = index == manager.Stages.Count - 1;
            Text.Font = last ? GameFont.Medium : GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            string label = manager.StageLabel(index);
            if (won)
                GUI.DrawTexture(new Rect(box.x + 4f, box.y + 4f, 16f, 16f), Widgets.CheckboxOnTex);
            GUI.color = won || current ? Color.white : UnitTabUI.Greyed;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, inner.height * 0.6f), label);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(inner.x, inner.y + inner.height * 0.6f, inner.width, inner.height * 0.4f), BoxStatus(index, manager));
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            Widgets.DrawHighlightIfMouseover(box);
            QuestScriptDef script = manager.Stages[index];
            TooltipHandler.TipRegion(box, () => script.LabelCap + "\n\n" + script.description + "\n\n"
                + "PMC_CampaignIntelCost".Translate(manager.CostOf(index)).CapitalizeFirst(), 7331 + index);
        }

        private static string BoxStatus(int index, CampaignManager manager)
        {
            if (index < manager.Stage)
            {
                int tick = index < manager.StageWonTicks.Count ? manager.StageWonTicks[index] : -1;
                return tick >= 0 ? "PMC_CampaignDay".Translate(GenDate.DaysPassedAt(tick)).Resolve() : "";
            }
            if (index == manager.Stage)
            {
                Quest mission = manager.Mission;
                if (mission?.State == QuestState.Ongoing)
                    return "PMC_CampaignUnderWay".Translate();
                if (mission?.State == QuestState.NotYetAccepted)
                    return "PMC_CampaignOffered".Translate();
                if (manager.StageUnlocked)
                    return "PMC_CampaignUnlocked".Translate();
            }
            return "PMC_CampaignIntelCost".Translate(manager.CostOf(index));
        }

        // ---------------- status lines ----------------

        private void DrawStatus(Rect view, ref float curY, CampaignManager manager)
        {
            CampaignDef def = CampaignManager.Def;
            int cost = manager.CurrentCost;
            string stage = manager.StageLabel(manager.Stage);
            if (manager.StageUnlocked || manager.Mission != null)
                Label(view, ref curY, "PMC_CampaignNextUnlocked".Translate(stage.Named("STAGE")));
            else
                Label(view, ref curY, "PMC_CampaignNext".Translate(stage.Named("STAGE"), manager.Pool.Named("POOL"), cost.Named("COST"),
                    Mathf.Max(0, cost - manager.Pool).Named("MORE")));
            DrawUnanalyzed(view, ref curY, manager);

            Faction target = manager.Target;
            if (target != null)
            {
                string chance = (def.dropChance * PlanManager.IntelDropFactor()).ToStringPercent("0");
                Label(view, ref curY, "PMC_CampaignIntelFrom".Translate(target.Name.Named("TARGET"), chance.Named("CHANCE"),
                    def.contractIntel.ToString().Named("ANY"), def.targetContractIntel.ToString().Named("AGAINST")), UnitTabUI.Heading);
            }

            // The FOB, once found.
            if (manager.FOBTile.Valid)
            {
                Map home = Redeployment.HomeMap();
                int tiles = home != null ? Find.WorldGrid.TraversalDistanceBetween(home.Tile, manager.FOBTile) : 0;
                Label(view, ref curY, "PMC_CampaignFOBFound".Translate(tiles), UnitTabUI.Heading);
            }
            else
                Label(view, ref curY, "PMC_CampaignFOBUnknown".Translate(), UnitTabUI.Heading);

            curY += 6f;
            DrawMission(view, ref curY, manager);
        }

        private void DrawUnanalyzed(Rect view, ref float curY, CampaignManager manager)
        {
            int total = unanalyzed.Values.Sum();
            if (total <= 0)
                return;
            string where = string.Join(", ", unanalyzed.Select(kv => kv.Key.Parent.LabelCap + " " + kv.Value));
            string text = "PMC_CampaignUnanalyzed".Translate(total.Named("COUNT"), where.Named("WHERE"));
            if (manager.InCampaign && !manager.StageUnlocked && manager.Mission == null && manager.Pool < manager.CurrentCost
                && manager.Pool + total >= manager.CurrentCost)
            {
                text += " " + "PMC_CampaignUnanalyzedEnough".Translate();
            }
            Label(view, ref curY, text, UnitTabUI.Good);
        }

        private static void DrawMission(Rect view, ref float curY, CampaignManager manager)
        {
            Quest mission = manager.Mission;
            string text;
            if (mission != null && mission.State == QuestState.NotYetAccepted)
            {
                int left = mission.TicksUntilExpiry;
                text = "PMC_CampaignMissionOffered".Translate(mission.name.Named("QUEST"),
                    (left > 0 ? left.ToStringTicksToPeriod() : "-").Named("LEFT"));
            }
            else if (mission != null && mission.State == QuestState.Ongoing)
                text = "PMC_CampaignMissionOngoing".Translate(mission.name.Named("QUEST"));
            else if (manager.StageUnlocked && manager.ReofferTick > 0)
                text = "PMC_CampaignMissionReoffer".Translate(Mathf.Max(0f, (manager.ReofferTick - Find.TickManager.TicksGame) / (float)GenDate.TicksPerDay).ToString("0.#"));
            else
                text = "PMC_CampaignMissionNone".Translate();
            float buttonW = 130f;
            float h = Mathf.Max(28f, Text.CalcHeight(text, view.width - buttonW - 10f));
            Widgets.Label(new Rect(0f, curY, view.width - buttonW - 10f, h), text);
            if (mission != null && (mission.State == QuestState.NotYetAccepted || mission.State == QuestState.Ongoing)
                && Widgets.ButtonText(new Rect(view.width - buttonW, curY, buttonW, 28f), "PMC_CampaignOpenQuest".Translate()))
            {
                Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
                ((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(mission);
            }
            curY += h + 4f;
        }

        // ---------------- history ----------------

        private static void DrawHistory(Rect view, ref float curY, CampaignManager manager)
        {
            UnitTabUI.SectionHeading(view, ref curY, "PMC_CampaignHistory".Translate());
            if (manager.History.Count == 0)
            {
                Label(view, ref curY, "PMC_CampaignHistoryNone".Translate(), UnitTabUI.Greyed);
                return;
            }
            for (int i = manager.History.Count - 1; i >= 0; i--)
            {
                CampaignRecord record = manager.History[i];
                string line = "PMC_CampaignHistoryLine".Translate(record.operation.Named("OPERATION"), record.targetName.Named("TARGET"),
                    GenDate.DaysPassedAt(record.wonTick).Named("DAY"));
                if (record.assaultMembers > 0)
                    line += "  " + "PMC_CampaignHistoryAssault".Translate(record.assaultMembers);
                Label(view, ref curY, line);
            }
        }

        private static void Label(Rect view, ref float curY, string text, Color? color = null)
        {
            Text.Font = GameFont.Small;
            float h = Mathf.Max(22f, Text.CalcHeight(text, view.width));
            GUI.color = color ?? Color.white;
            Widgets.Label(new Rect(0f, curY, view.width, h), text);
            GUI.color = Color.white;
            curY += h;
        }
    }
}
