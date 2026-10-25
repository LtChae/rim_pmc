using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// The Supply sub-tab (read-only): when the next drop comes and where, what drives its size, a live forecast
    /// of each entitlement line per drop map, and the Quartermaster's status.
    /// </summary>
    public class UnitTab_Supply
    {
        private const int RebuildFrames = 60;

        private Vector2 scroll;
        private float viewHeight = 500f;
        private int builtFrame = -RebuildFrames;

        private readonly List<Map> dropMaps = new List<Map>();
        private Dictionary<Map, int> headcount = new Dictionary<Map, int>();
        private readonly Dictionary<Map, List<SupplyForecastLine>> forecasts = new Dictionary<Map, List<SupplyForecastLine>>();

        private void Rebuild()
        {
            builtFrame = Time.frameCount;
            dropMaps.Clear();
            forecasts.Clear();
            dropMaps.AddRange(Find.Maps.Where(m => m.IsPlayerHome && SupplyDrops.DropPoint(m) != null));
            headcount = dropMaps.Count > 0 ? SupplyDrops.Headcount(dropMaps) : new Dictionary<Map, int>();
            foreach (Map map in dropMaps)
                forecasts[map] = SupplyDrops.Forecast(map, headcount[map]);
        }

        private static string DateIn(int ticksFromNow, Map map)
        {
            long abs = Find.TickManager.TicksAbs + ticksFromNow;
            Vector2 location = map != null ? Find.WorldGrid.LongLatOf(map.Tile) : Vector2.zero;
            return GenDate.DateFullStringWithHourAt(abs, location);
        }

        public void Draw(Rect rect)
        {
            if (Time.frameCount - builtFrame >= RebuildFrames)
                Rebuild();
            PMCGameComponent comp = PMCGameComponent.Instance;
            var view = new Rect(0f, 0f, rect.width - 16f, viewHeight);
            Widgets.BeginScrollView(rect, ref scroll, view);
            float curY = 0f;
            Text.Font = GameFont.Small;
            Map firstMap = dropMaps.FirstOrDefault() ?? Find.AnyPlayerHomeMap;

            // ---- timing ----
            UnitTabUI.SectionHeading(view, ref curY, "PMC_SupplyTiming".Translate());
            int ticks = Mathf.Max(0, comp.TicksUntilSupply);
            Label(view, ref curY, "PMC_SupplyNextDrop".Translate(ticks.ToStringTicksToPeriod().Named("IN"), DateIn(ticks, firstMap).Named("DATE")));
            if (comp.NextDropLost)
                Label(view, ref curY, "PMC_SupplyNextLost".Translate(), UnitTabUI.Lapsed);
            float intervalFactor = PlanManager.SupplyIntervalFactor();
            string interval = "PMC_SupplyInterval".Translate((PMCGameComponent.CurrentSupplyIntervalTicks / (float)GenDate.TicksPerDay).ToString("0.0"),
                Entitlement.Def.intervalDays.ToString("0.#"));
            if (intervalFactor < 0.999f)
                interval += "  " + "PMC_SupplyLogisticsFactor".Translate(intervalFactor.ToStringPercent("0"));
            Label(view, ref curY, interval, UnitTabUI.Heading);
            if (comp.LastDropTick >= 0)
                Label(view, ref curY, "PMC_SupplyLastDrop".Translate(DateIn(comp.LastDropTick - Find.TickManager.TicksGame, firstMap).Named("DATE"),
                    comp.LastDropCount.Named("COUNT")), UnitTabUI.Heading);
            curY += 6f;

            // ---- size ----
            UnitTabUI.SectionHeading(view, ref curY, "PMC_SupplySize".Translate());
            int total = headcount.Values.Sum();
            Label(view, ref curY, "PMC_SupplyHeadcount".Translate(total));
            float standingFactor = SupplyDrops.StandingFactor;
            string standing = "PMC_SupplyStanding".Translate(Standing.Value.Named("STANDING"), standingFactor.ToStringPercent("0").Named("FACTOR"));
            if (PlanManager.StandingShortfallFactor() < 0.999f && standingFactor < 0.999f)
                standing += "  " + "PMC_SupplyStandingLogistics".Translate(Standing.SupplyFactor.ToStringPercent("0"));
            Label(view, ref curY, standing);
            if (CommandState.Current?.Understrength == true && Capacity.Excess() > 0)
                Label(view, ref curY, "PMC_SupplyUnderstrength".Translate(Capacity.Excess()), UnitTabUI.Lapsed);
            curY += 6f;

            // ---- forecast ----
            if (dropMaps.Count == 0)
            {
                UnitTabUI.SectionHeading(view, ref curY, "PMC_SupplyForecast".Translate());
                Label(view, ref curY, "PMC_SupplyNoDropPoint".Translate(), UnitTabUI.Lapsed);
            }
            foreach (Map map in dropMaps)
            {
                Building point = SupplyDrops.DropPoint(map);
                UnitTabUI.SectionHeading(view, ref curY, "PMC_SupplyForecastFor".Translate(map.Parent.LabelCap.Named("MAP"),
                    point.LabelCap.Named("POINT"), headcount[map].Named("COUNT")));
                DrawForecast(view, ref curY, forecasts[map]);
                curY += 8f;
            }

            // ---- quartermaster ----
            UnitTabUI.SectionHeading(view, ref curY, "PMC_SupplyQuartermaster".Translate());
            if (comp.QuartermasterAway)
                Label(view, ref curY, "PMC_SupplyQuartermasterAway".Translate(DateIn(comp.QuartermasterAwayUntil - Find.TickManager.TicksGame, firstMap)), UnitTabUI.Lapsed);
            else if (Find.Maps.Any(m => Quartermaster.ShipOver(m) != null))
                Label(view, ref curY, "PMC_SupplyQuartermasterInOrbit".Translate());
            else
                Label(view, ref curY, "PMC_SupplyQuartermasterNone".Translate(), UnitTabUI.Heading);

            viewHeight = Mathf.Max(curY + 10f, rect.height - 4f);
            Widgets.EndScrollView();
            GUI.color = Color.white;
        }

        private static void Label(Rect view, ref float curY, string text, Color? color = null)
        {
            float h = Mathf.Max(22f, Text.CalcHeight(text, view.width));
            GUI.color = color ?? Color.white;
            Widgets.Label(new Rect(0f, curY, view.width, h), text);
            GUI.color = Color.white;
            curY += h;
        }

        private static void DrawForecast(Rect view, ref float curY, List<SupplyForecastLine> lines)
        {
            float itemW = view.width * 0.4f, colW = (view.width - itemW) / 3f;
            Text.Font = GameFont.Tiny;
            GUI.color = UnitTabUI.Heading;
            Widgets.Label(new Rect(0f, curY, itemW, 20f), "PMC_SupplyColItem".Translate());
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(new Rect(itemW, curY, colW, 20f), "PMC_SupplyColAuthorized".Translate());
            Widgets.Label(new Rect(itemW + colW, curY, colW, 20f), "PMC_SupplyColOnHand".Translate());
            Widgets.Label(new Rect(itemW + colW * 2f, curY, colW, 20f), "PMC_SupplyColNextDrop".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            curY += 20f;
            Text.Font = GameFont.Small;
            for (int i = 0; i < lines.Count; i++)
            {
                SupplyForecastLine line = lines[i];
                var row = new Rect(0f, curY, view.width, 24f);
                if (i % 2 == 1)
                    Widgets.DrawLightHighlight(row);
                Widgets.DefIcon(new Rect(0f, curY + 2f, 20f, 20f), line.entry.thing, line.entry.stuff);
                Widgets.Label(new Rect(24f, curY, itemW - 24f, 24f), line.entry.thing.LabelCap.ToString().Truncate(itemW - 24f));
                Text.Anchor = TextAnchor.UpperRight;
                Widgets.Label(new Rect(itemW, curY, colW, 24f), Mathf.RoundToInt(line.authorized).ToString());
                Widgets.Label(new Rect(itemW + colW, curY, colW, 24f), line.onHand.ToString());
                int drop = Mathf.RoundToInt(line.wouldDrop);
                GUI.color = drop > 0 ? UnitTabUI.Good : UnitTabUI.Greyed;
                Widgets.Label(new Rect(itemW + colW * 2f, curY, colW, 24f), drop.ToString());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                curY += 24f;
            }
            Text.Font = GameFont.Tiny;
            GUI.color = UnitTabUI.Greyed;
            Widgets.Label(new Rect(0f, curY, view.width, 18f), "PMC_SupplyForecastNote".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            curY += 20f;
        }
    }
}
