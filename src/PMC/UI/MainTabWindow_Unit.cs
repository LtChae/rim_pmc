using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>The Unit main tab: Plans, Roster, Supply and Campaign sub-tabs (TabRecords, as Research has).</summary>
    public class MainTabWindow_Unit : MainTabWindow
    {
        public enum Page { Plans, Roster, Supply, Campaign }

        /// <summary>The open sub-tab, kept while the game runs.</summary>
        public static Page CurrentPage = Page.Plans;

        private readonly UnitTab_Plans plansTab = new UnitTab_Plans();
        private readonly UnitTab_Roster rosterTab = new UnitTab_Roster();
        private readonly UnitTab_Supply supplyTab = new UnitTab_Supply();
        private readonly UnitTab_Campaign campaignTab = new UnitTab_Campaign();
        private List<TabRecord> tabs;

        public override Vector2 RequestedTabSize => new Vector2(1010f, 640f);

        public override void PreOpen()
        {
            base.PreOpen();
            PlanManager.Current?.Recount();
            tabs = new List<TabRecord>
            {
                Tab(Page.Plans, "PMC_UnitTabPlans"),
                Tab(Page.Roster, "PMC_UnitTabRoster"),
                Tab(Page.Supply, "PMC_UnitTabSupply"),
                Tab(Page.Campaign, "PMC_UnitTabCampaign")
            };
        }

        private static TabRecord Tab(Page page, string key) =>
            new TabRecord(key.Translate(), () => CurrentPage = page, () => CurrentPage == page);

        public override void DoWindowContents(Rect inRect)
        {
            Rect body = inRect;
            body.yMin += TabDrawer.TabHeight;
            Widgets.DrawMenuSection(body);
            TabDrawer.DrawTabs(body, tabs);
            body = body.ContractedBy(10f);
            if (PlanManager.Current == null)
                return;
            switch (CurrentPage)
            {
                case Page.Plans:
                    plansTab.Draw(body);
                    break;
                case Page.Roster:
                    rosterTab.Draw(body);
                    break;
                case Page.Supply:
                    supplyTab.Draw(body);
                    break;
                case Page.Campaign:
                    campaignTab.Draw(body);
                    break;
            }
        }
    }

    /// <summary>Shared colors and textures for the Unit tab.</summary>
    [StaticConstructorOnStartup]
    public static class UnitTabUI
    {
        public static readonly Texture2D BarFill = SolidColorMaterials.NewSolidColorTexture(new Color(0.35f, 0.55f, 0.75f));
        public static readonly Texture2D BarFillLapsed = SolidColorMaterials.NewSolidColorTexture(new Color(0.7f, 0.25f, 0.2f));
        public static readonly Texture2D BarFillDraft = SolidColorMaterials.NewSolidColorTexture(new Color(0.45f, 0.65f, 0.4f));
        public static readonly Texture2D BarBg = SolidColorMaterials.NewSolidColorTexture(new Color(0.12f, 0.12f, 0.12f));

        public static readonly Color Greyed = new Color(1f, 1f, 1f, 0.45f);
        public static readonly Color Lapsed = new Color(0.95f, 0.45f, 0.35f);
        public static readonly Color Good = new Color(0.55f, 0.85f, 0.55f);
        public static readonly Color Heading = new Color(0.8f, 0.8f, 0.8f);

        public const float RowHeight = 28f;

        public static void Bar(Rect rect, float percent, Texture2D fill) => Widgets.FillableBar(rect, Mathf.Clamp01(percent), fill, BarBg, true);

        /// <summary>A small grey section heading; advances curY.</summary>
        public static void SectionHeading(Rect area, ref float curY, string text)
        {
            Text.Font = GameFont.Small;
            GUI.color = Heading;
            var rect = new Rect(area.x, curY, area.width, 24f);
            Widgets.Label(rect, text);
            GUI.color = Color.white;
            Widgets.DrawLineHorizontal(area.x, curY + 23f, area.width, new Color(1f, 1f, 1f, 0.15f));
            curY += 26f;
        }

        public static string Days(float days) => "PMC_UnitDays".Translate(days.ToString("0.0"));

        public static string Hours(float hours) => "PMC_UnitHours".Translate(hours.ToString("0.#"));

        public static string PerDay(float hours) => "PMC_UnitPerDay".Translate(hours.ToString("0.0"));
    }
}
