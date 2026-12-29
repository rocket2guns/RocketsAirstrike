using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace AirstrikeMod
{
    public class AirstrikeMod : Mod
    {
        public static AirstrikeModSettings Settings;

        public AirstrikeMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<AirstrikeModSettings>();

            var harmony = new Harmony("Rockets.Airstrike");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }

        public override string SettingsCategory() => "ROCKET_SettingsCategory".Translate();

        private enum SettingsTab { General, Debug }
        private static SettingsTab currentTab = SettingsTab.General;
        private static readonly List<TabRecord> tabBuf = new();

        // Created on first draw: TabRecord and Listing_Standard load textures in their static constructors, which must not run from the mod constructor.
        private static TabRecord generalTab;
        private static TabRecord debugTab;
        private static Listing_Standard listing;

        private static LanguageKey fuelLabelLanguage;
        private static float fuelLabelScale = float.NaN;
        private static TaggedString fuelLabel;

        public override void DoSettingsWindowContents(Rect inRect)
        {
            const float tabBarHeight = 32f;
            var contentRect = new Rect(inRect.x, inRect.y + tabBarHeight, inRect.width, inRect.height - tabBarHeight);

            generalTab ??= new TabRecord(null, () => currentTab = SettingsTab.General, false);
            debugTab ??= new TabRecord(null, () => currentTab = SettingsTab.Debug, false);
            generalTab.label = "ROCKET_TabGeneral".Translate();
            generalTab.selected = currentTab is SettingsTab.General;
            debugTab.label = "ROCKET_TabDebug".Translate();
            debugTab.selected = currentTab is SettingsTab.Debug;
            tabBuf.Clear();
            tabBuf.Add(generalTab);
            tabBuf.Add(debugTab);

            Widgets.DrawMenuSection(contentRect);
            TabDrawer.DrawTabs(contentRect, tabBuf);

            var inner = contentRect.ContractedBy(12f);
            switch (currentTab)
            {
                case SettingsTab.General: DrawGeneralTab(inner); break;
                case SettingsTab.Debug: DrawDebugTab(inner); break;
            }
        }

        private static TaggedString FuelLabel()
        {
            var language = LanguageKey.Current;
            if (Settings.fuelScale.Equals(fuelLabelScale) && language.Equals(fuelLabelLanguage)) return fuelLabel;
            fuelLabelLanguage = language;
            fuelLabelScale = Settings.fuelScale;
            fuelLabel = "ROCKET_FuelScaleLabel".Translate((Settings.fuelScale * 100f).ToString("0"));
            return fuelLabel;
        }

        private static void DrawGeneralTab(Rect rect)
        {
            listing ??= new Listing_Standard();
            listing.Begin(rect);
            Text.Font = GameFont.Small;

            listing.Label(FuelLabel());
            Settings.fuelScale = listing.Slider(Settings.fuelScale, 0f, 1f);

            listing.Gap(6f);
            listing.CheckboxLabeled(
                "ROCKET_ParadropInjuriesLabel".Translate(),
                ref Settings.paradropInjuries,
                "ROCKET_ParadropInjuriesDesc".Translate());

            listing.End();
        }

        private static void DrawDebugTab(Rect rect)
        {
            listing ??= new Listing_Standard();
            listing.Begin(rect);
            Text.Font = GameFont.Small;

            GUI.color = new Color(0.7f, 0.7f, 0.7f);
            listing.Label("ROCKET_DebugTabBlurb".Translate());
            GUI.color = Color.white;
            listing.Gap(6f);

            listing.CheckboxLabeled(
                "ROCKET_DebugDrawFlightPathLabel".Translate(),
                ref Settings.debugDrawFlightPath,
                "ROCKET_DebugDrawFlightPathDesc".Translate());

            listing.End();
        }
    }

    public class AirstrikeModSettings : ModSettings
    {
        public float fuelScale = 1f;
        public bool debugDrawFlightPath;
        public bool paradropInjuries = true;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref fuelScale, nameof(fuelScale), 1f);
            Scribe_Values.Look(ref debugDrawFlightPath, nameof(debugDrawFlightPath));
            Scribe_Values.Look(ref paradropInjuries, nameof(paradropInjuries), true);
        }
    }
}
