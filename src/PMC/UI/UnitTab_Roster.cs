using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>
    /// The Roster sub-tab (read-only): capacity, the officers with their command points, plan slots and staff hours,
    /// then one row per rank, plus members away or held and the follower count.
    /// </summary>
    public class UnitTab_Roster
    {
        private const int RebuildFrames = 30;

        private Vector2 scroll;
        private float viewHeight = 500f;
        private int builtFrame = -RebuildFrames;

        private readonly List<Pawn> members = new List<Pawn>();
        private readonly List<Pawn> held = new List<Pawn>();
        private int followers;

        private void Rebuild()
        {
            builtFrame = Time.frameCount;
            members.Clear();
            held.Clear();
            followers = 0;
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction)
            {
                if (!pawn.RaceProps.Humanlike)
                    continue;
                if (Membership.IsMember(pawn))
                    (Membership.CountsTowardCapacity(pawn) ? members : held).Add(pawn);
                else if (pawn.IsFreeColonist)
                    followers++;
            }
            foreach (Faction faction in Find.FactionManager.AllFactionsListForReading)
            {
                if (faction.kidnapped == null)
                    continue;
                foreach (Pawn pawn in faction.kidnapped.KidnappedPawnsListForReading)
                {
                    if (!pawn.Dead && Membership.IsMember(pawn) && !held.Contains(pawn))
                        held.Add(pawn);
                }
            }
        }

        public void Draw(Rect rect)
        {
            if (Time.frameCount - builtFrame >= RebuildFrames)
                Rebuild();
            PlanManager manager = PlanManager.Current;
            CommandState command = CommandState.Current;

            var view = new Rect(0f, 0f, rect.width - 16f, viewHeight);
            Widgets.BeginScrollView(rect, ref scroll, view);
            float curY = 0f;
            Text.Font = GameFont.Small;

            // ---- capacity header ----
            int total = Capacity.Total(), used = Capacity.Used();
            string header = "PMC_RosterHeader".Translate(used.Named("USED"), total.Named("TOTAL"), manager.UnitSize.Named("SIZE"),
                manager.Slots.Named("SLOTS"), manager.ProducedPerDay().ToString("0.0").Named("HOURS"));
            Widgets.Label(new Rect(0f, curY, view.width, 24f), header);
            curY += 24f;
            string state;
            if (command?.Understrength == true)
                state = "PMC_RosterUnderstrength".Translate(Capacity.Excess());
            else if (command?.Overstretched == true)
                state = "PMC_RosterOverstretched".Translate(Capacity.Excess(), command.GraceTicksLeft.ToStringTicksToPeriod());
            else
                state = "PMC_RosterCapacityOk".Translate(Capacity.Free());
            GUI.color = command?.Overstretched == true ? UnitTabUI.Lapsed : UnitTabUI.Heading;
            Widgets.Label(new Rect(0f, curY, view.width, 24f), state);
            GUI.color = Color.white;
            curY += 30f;

            // ---- officers and acting commander ----
            UnitTabUI.SectionHeading(view, ref curY, "PMC_RosterOfficers".Translate());
            Pawn acting = command?.ActingCommander;
            List<Pawn> officers = members.Where(p => p != acting && (Membership.IsOfficer(p) || Capacity.ProvidesCommand(p)))
                .OrderByDescending(p => Membership.RankOf(p).seniority).ToList();
            if (officers.Count == 0 && acting == null)
            {
                GUI.color = UnitTabUI.Lapsed;
                Widgets.Label(new Rect(0f, curY, view.width, 24f), "PMC_RosterNoOfficers".Translate());
                GUI.color = Color.white;
                curY += 26f;
            }
            foreach (Pawn officer in officers)
                DrawOfficerRow(view, ref curY, officer, manager, acting: false);
            if (acting != null)
                DrawOfficerRow(view, ref curY, acting, manager, acting: true);
            curY += 8f;

            // ---- ranks ----
            UnitTabUI.SectionHeading(view, ref curY, "PMC_RosterRanks".Translate());
            foreach (RoyalTitleDef rank in PMC_DefOf.PMC_Company.RoyalTitlesAwardableInSeniorityOrderForReading.AsEnumerable().Reverse())
            {
                if (Membership.IsOfficerRank(rank))
                    continue;
                List<Pawn> atRank = members.Where(p => Membership.RankOf(p) == rank).OrderBy(p => p.LabelShort).ToList();
                DrawRankRow(view, ref curY, rank, atRank);
            }
            curY += 8f;

            // ---- away, held, followers ----
            List<Pawn> away = members.Where(p => AwayReason(p) != null).ToList();
            if (away.Count > 0 || held.Count > 0)
            {
                UnitTabUI.SectionHeading(view, ref curY, "PMC_RosterAwayHeld".Translate());
                foreach (Pawn pawn in away)
                    DrawNoteRow(view, ref curY, pawn, AwayReason(pawn), UnitTabUI.Heading);
                foreach (Pawn pawn in held)
                    DrawNoteRow(view, ref curY, pawn, "PMC_RosterHeld".Translate(), UnitTabUI.Lapsed);
                curY += 8f;
            }
            GUI.color = UnitTabUI.Heading;
            Widgets.Label(new Rect(0f, curY, view.width, 24f), "PMC_RosterFollowers".Translate(followers));
            GUI.color = Color.white;
            curY += 26f;

            viewHeight = Mathf.Max(curY + 10f, rect.height - 4f);
            Widgets.EndScrollView();
        }

        private static void DrawOfficerRow(Rect view, ref float curY, Pawn pawn, PlanManager manager, bool acting)
        {
            var row = new Rect(0f, curY, view.width, UnitTabUI.RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            Text.Anchor = TextAnchor.MiddleLeft;
            float x = 0f;
            string rank = Membership.RankOf(pawn)?.GetLabelCapFor(pawn) ?? "-";
            Widgets.Label(new Rect(x, row.y, 150f, row.height), rank.Truncate(150f));
            x += 154f;
            NameButton(new Rect(x, row.y, 150f, row.height), pawn);
            x += 158f;
            Text.Font = GameFont.Tiny;
            int points;
            string pointsText;
            if (acting)
            {
                points = PMC_DefOf.PMC_Command.actingCommanderPoints;
                pointsText = "PMC_RosterActingPoints".Translate(points);
            }
            else
            {
                points = Capacity.CommandPoints(pawn);
                int fromRank = Membership.RankInfo(Membership.RankOf(pawn))?.commandPoints ?? 0;
                pointsText = points > fromRank
                    ? "PMC_RosterCommandPointsSocial".Translate(points, points - fromRank).Resolve()
                    : "PMC_RosterCommandPoints".Translate(points).Resolve();
            }
            Widgets.Label(new Rect(x, row.y, 190f, row.height), pointsText);
            x += 194f;
            int slots = acting ? PMC_DefOf.PMC_Command.actingCommanderPlanSlots : PlanManager.PlanSlots(pawn);
            Widgets.Label(new Rect(x, row.y, 110f, row.height), "PMC_RosterPlanSlots".Translate(slots));
            x += 114f;
            Widgets.Label(new Rect(x, row.y, 170f, row.height), "PMC_RosterStaffHours".Translate(manager.ProducedPerDay(pawn).ToString("0.0")));
            x += 174f;
            if (acting)
            {
                GUI.color = UnitTabUI.Good;
                Widgets.Label(new Rect(x, row.y, row.width - x, row.height), "PMC_RosterActingCommander".Translate());
                GUI.color = Color.white;
            }
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            curY += UnitTabUI.RowHeight;
        }

        private static void DrawRankRow(Rect view, ref float curY, RoyalTitleDef rank, List<Pawn> pawns)
        {
            const float labelW = 150f, nameW = 128f, lineH = 22f;
            float usable = view.width - labelW;
            int perLine = Mathf.Max(1, Mathf.FloorToInt(usable / nameW));
            int lines = Mathf.Max(1, Mathf.CeilToInt(pawns.Count / (float)perLine));
            var row = new Rect(0f, curY, view.width, lines * lineH + 6f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(0f, row.y, labelW, lineH), rank.LabelCap.ToString().Truncate(labelW - 4f));
            if (pawns.Count == 0)
            {
                GUI.color = UnitTabUI.Greyed;
                Widgets.Label(new Rect(labelW, row.y, usable, lineH), "-");
                GUI.color = Color.white;
            }
            for (int i = 0; i < pawns.Count; i++)
            {
                var cell = new Rect(labelW + (i % perLine) * nameW, row.y + (i / perLine) * lineH, nameW - 4f, lineH);
                Pawn pawn = pawns[i];
                string marker = Marker(pawn);
                if (marker != null)
                    GUI.color = UnitTabUI.Good;
                NameButton(cell, pawn, marker != null ? "★ " : null);
                GUI.color = Color.white;
                TooltipHandler.TipRegion(cell, () => MemberTip(pawn), pawn.thingIDNumber);
            }
            Text.Anchor = TextAnchor.UpperLeft;
            curY += row.height;
        }

        private static void DrawNoteRow(Rect view, ref float curY, Pawn pawn, string note, Color color)
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            NameButton(new Rect(0f, curY, 150f, 22f), pawn);
            GUI.color = color;
            Widgets.Label(new Rect(154f, curY, view.width - 154f, 22f), note);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            curY += 22f;
        }

        /// <summary>The pawn's name as a button: click to select it and jump the camera there.</summary>
        private static void NameButton(Rect rect, Pawn pawn, string prefix = null)
        {
            Widgets.DrawHighlightIfMouseover(rect);
            Widgets.Label(rect, (prefix + pawn.LabelShortCap).Truncate(rect.width));
            if (Widgets.ButtonInvisible(rect))
                CameraJumper.TryJumpAndSelect(pawn);
        }

        /// <summary>"Promotion due", "eligible for commission", or null.</summary>
        private static string Marker(Pawn pawn)
        {
            if (Membership.IsSoldier(pawn) && MembershipActions.CanBeCommissioned(pawn).Accepted)
                return "PMC_RosterCommissionEligible".Translate();
            if (MembershipActions.CanBePromoted(pawn))
                return "PMC_RosterPromotionDue".Translate();
            return null;
        }

        private static string MemberTip(Pawn pawn)
        {
            Faction pmc = PMCFaction.Faction;
            int favor = pmc != null ? pawn.royalty?.GetFavor(pmc) ?? 0 : 0;
            RoyalTitleDef next = MembershipActions.NextPromotion(pawn);
            string text = pawn.LabelCap + " (" + Membership.RankOf(pawn)?.GetLabelCapFor(pawn) + ")\n\n";
            text += next != null
                ? "PMC_RosterPerformanceNext".Translate(favor.Named("HAVE"), next.favorCost.Named("COST"), next.GetLabelCapFor(pawn).Named("RANK")).Resolve()
                : "PMC_RosterPerformance".Translate(favor).Resolve();
            if (CommandState.IsActingCommander(pawn))
                text += "\n" + "PMC_RosterActingCommander".Translate();
            string marker = Marker(pawn);
            if (marker != null)
                text += "\n" + marker;
            return text;
        }

        /// <summary>Why a counted member is off the home maps (caravan, in transit, another map), or null.</summary>
        private static string AwayReason(Pawn pawn)
        {
            if (pawn.GetCaravan() != null)
                return "PMC_RosterAwayCaravan".Translate();
            Map map = pawn.MapHeld;
            if (map == null)
                return "PMC_RosterAwayTransit".Translate();
            if (!map.IsPlayerHome)
                return "PMC_RosterAwayMap".Translate(map.Parent?.LabelCap ?? "?");
            return null;
        }
    }
}
