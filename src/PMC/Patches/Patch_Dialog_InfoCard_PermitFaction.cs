using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// The permits card always opens on the Empire (StatsReportUtility.Reset), and its tab is hidden when there is no
    /// Empire. A member's card opens on the company instead, unless they hold a title in the faction already selected.
    /// The card's faction switch button still works when both factions have permits.
    /// </summary>
    [HarmonyPatch(typeof(Dialog_InfoCard), MethodType.Constructor, typeof(Thing), typeof(Precept_ThingStyle))]
    public static class Patch_Dialog_InfoCard_PermitFaction
    {
        public static void Postfix(Thing thing)
        {
            if (!(thing is Pawn pawn) || !Membership.IsMember(pawn))
                return;
            Faction selected = PermitsCardUtility.selectedFaction;
            if (selected == null || pawn.royalty.GetCurrentTitle(selected) == null)
                PermitsCardUtility.selectedFaction = PMCFaction.Faction;
        }
    }
}
