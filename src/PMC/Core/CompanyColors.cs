using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>The company palette, on the PMC FactionDef. Each company on a planet takes a color no other uses.</summary>
    public class CompanyColorsExtension : DefModExtension
    {
        public List<Color> colors = new List<Color>();

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (colors.NullOrEmpty())
                yield return "CompanyColorsExtension has no colors";
        }
    }

    /// <summary>
    /// Gives each company its own color. It is stored in vanilla's Faction.color (saved with the faction), so the
    /// world map, faction icons and permit menus show it without further patches. Issued uniforms take the
    /// employer's color, and company personnel wear their own company's.
    /// </summary>
    public static class CompanyColors
    {
        public static List<Color> Palette => PMC_DefOf.PMC_Company.GetModExtension<CompanyColorsExtension>()?.colors;

        /// <summary>The company's color, assigning one first if it has none yet.</summary>
        public static Color Of(Faction company)
        {
            if (company == null)
                return Color.white;
            if (company.color == null && PMCFaction.IsPMC(company))
                Assign(company);
            return company.Color;
        }

        /// <summary>Gives every company that has no palette color one (new worlds and older saves).</summary>
        public static void AssignMissing()
        {
            foreach (Faction company in PMCFaction.All)
            {
                if (company.color == null)
                    Assign(company);
            }
        }

        /// <summary>A random palette color no other company uses; with more companies than colors, the least used one.</summary>
        private static void Assign(Faction company)
        {
            List<Color> palette = Palette;
            if (palette.NullOrEmpty())
                return;
            List<Color> taken = Find.FactionManager.AllFactionsListForReading
                .Where(f => f != company && PMCFaction.IsPMC(f) && f.color != null)
                .Select(f => f.color.Value).ToList();
            int leastUses = palette.Min(c => taken.Count(t => t.IndistinguishableFrom(c)));
            company.color = palette.Where(c => taken.Count(t => t.IndistinguishableFrom(c)) == leastUses).RandomElement();
        }
    }

    /// <summary>A new company takes its color as it is generated.</summary>
    [HarmonyPatch(typeof(FactionGenerator), nameof(FactionGenerator.NewGeneratedFaction), typeof(PlanetLayer), typeof(FactionGeneratorParms))]
    public static class Patch_FactionGenerator_NewGeneratedFaction
    {
        public static void Postfix(Faction __result) => CompanyColors.Of(__result);
    }

    /// <summary>Company personnel wear their company's color, so rival troops can be told apart in a fight.</summary>
    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), typeof(PawnGenerationRequest))]
    public static class Patch_PawnGenerator_GeneratePawn
    {
        public static void Postfix(Pawn __result)
        {
            if (__result?.apparel == null || !PMCFaction.IsPMC(__result.Faction))
                return;
            Color color = CompanyColors.Of(__result.Faction);
            foreach (Apparel apparel in __result.apparel.WornApparel)
            {
                if (apparel.TryGetComp<CompColorable>() != null)
                    apparel.SetColor(color, reportFailure: false);
            }
        }
    }
}
