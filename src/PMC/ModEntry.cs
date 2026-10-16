using HarmonyLib;
using UnityEngine;
using Verse;

namespace PMC
{
    /// <summary>Entry point. RimWorld instantiates every Verse.Mod subclass once, before defs load.</summary>
    public class PMCMod : Mod
    {
        public static PMCSettings Settings;

        public PMCMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<PMCSettings>();
            new Harmony(content.PackageId).PatchAll();
            Log.Message($"[PMC] loaded v{content.ModMetaData.ModVersion}");
        }

        public override string SettingsCategory() => "PMC_SettingsCategory".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.CheckboxLabeled("PMC_Settings_VerboseLogging".Translate(), ref Settings.verboseLogging,
                "PMC_Settings_VerboseLogging_Tip".Translate());
            list.End();
        }
    }

    public class PMCSettings : ModSettings
    {
        public bool verboseLogging;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref verboseLogging, "verboseLogging", false);
            base.ExposeData();
        }
    }
}
