using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Adds "Sign a service contract" to the company's comms console dialog while the colony is unsigned.
    /// The option goes before vanilla's closing "(Disconnect)" and, like vanilla's own requests, needs a negotiator
    /// who can use Social.
    /// </summary>
    [HarmonyPatch(typeof(FactionDialogMaker), nameof(FactionDialogMaker.FactionDialogFor))]
    public static class Patch_FactionDialogMaker_FactionDialogFor
    {
        public static void Postfix(Pawn negotiator, Faction faction, DiaNode __result)
        {
            if (__result == null || !PMCFaction.IsPMC(faction) || ServiceContract.Signed)
                return;
            Map map = negotiator?.Map;
            if (map == null || !map.IsPlayerHome)
                return;
            int index = System.Math.Max(0, __result.options.Count - 1);
            __result.options.Insert(index, SignOption(negotiator, faction, map));
        }

        public static DiaOption SignOption(Pawn negotiator, Faction faction, Map map)
        {
            var option = new DiaOption("PMC_SignContract".Translate());
            AcceptanceReport report = ServiceContract.CanSign();
            if (!report.Accepted)
            {
                option.Disable(report.Reason);
                return option;
            }
            if (negotiator.skills?.GetSkill(SkillDefOf.Social)?.TotallyDisabled ?? true)
            {
                option.Disable("WorkTypeDisablesOption".Translate(SkillDefOf.Social.label));
                return option;
            }

            var terms = new DiaNode("PMC_SignContract_Terms".Translate(faction.Named("FACTION"), negotiator.Named("NEGOTIATOR")));
            terms.options.Add(new DiaOption("PMC_SignContract_Confirm".Translate())
            {
                action = () => ServiceContract.Sign(map, sendFoundingOfficer: true),
                resolveTree = true
            });
            terms.options.Add(new DiaOption("GoBack".Translate())
            {
                linkLateBind = () => FactionDialogMaker.FactionDialogFor(negotiator, faction)
            });
            option.link = terms;
            return option;
        }
    }
}
