using HarmonyLib;
using UnityEngine;
using Verse;

namespace __NAMESPACE__
{
    /// <summary>Entry point. RimWorld instantiates every Verse.Mod subclass once, before defs load.</summary>
    public class __NAMESPACE__Mod : Mod
    {
        public static __NAMESPACE__Settings Settings;

        public __NAMESPACE__Mod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<__NAMESPACE__Settings>();
            new Harmony(content.PackageId).PatchAll(typeof(__NAMESPACE__Mod).Assembly);
            Log.Message($"[__NAMESPACE__] loaded v{content.ModMetaData.ModVersion}");
        }

        public override string SettingsCategory() => "__PREFIX___SettingsCategory".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.CheckboxLabeled("__PREFIX___Settings_VerboseLogging".Translate(), ref Settings.verboseLogging,
                "__PREFIX___Settings_VerboseLogging_Tip".Translate());
            list.End();
        }
    }

    public class __NAMESPACE__Settings : ModSettings
    {
        public bool verboseLogging;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref verboseLogging, "verboseLogging", false);
            base.ExposeData();
        }
    }
}
