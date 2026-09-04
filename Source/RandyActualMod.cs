using UnityEngine;
using Verse;

namespace RandyActual
{
    public class RandyActualSettings : ModSettings
    {
        public bool enabled = true;
        public bool applyToAllStorytellers;
        public bool flattenIncidentWeights = true;
        public bool logRolls;

        public PointsDistribution distribution = PointsDistribution.LogUniform;
        public float minPoints = RandyActualCore.EngineMinPoints;
        public float maxPoints = RandyActualCore.EngineMaxPoints;
        public int tierCount = 5;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref enabled, "enabled", defaultValue: true);
            Scribe_Values.Look(ref applyToAllStorytellers, "applyToAllStorytellers", defaultValue: false);
            Scribe_Values.Look(ref flattenIncidentWeights, "flattenIncidentWeights", defaultValue: true);
            Scribe_Values.Look(ref logRolls, "logRolls", defaultValue: false);
            Scribe_Values.Look(ref distribution, "distribution", PointsDistribution.LogUniform);
            Scribe_Values.Look(ref minPoints, "minPoints", RandyActualCore.EngineMinPoints);
            Scribe_Values.Look(ref maxPoints, "maxPoints", RandyActualCore.EngineMaxPoints);
            Scribe_Values.Look(ref tierCount, "tierCount", 5);
        }
    }

    public class RandyActualMod : Mod
    {
        public static RandyActualSettings Settings;

        public RandyActualMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<RandyActualSettings>();
        }

        public override string SettingsCategory()
        {
            return "ACTUALLY Randy Random";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard l = new Listing_Standard();
            l.Begin(inRect);

            l.CheckboxLabeled("Enabled", ref Settings.enabled,
                "This is the main switch. When it is off, the storyteller works like the " +
                "standard Randy Random.");

            l.CheckboxLabeled("Use for every storyteller", ref Settings.applyToAllStorytellers,
                "When this is off, the mod changes only the ACTUALLY Randy Random storyteller. " +
                "When it is on, the mod also removes wealth scaling from Cassandra, Phoebe, " +
                "Randy Random and all modded storytellers.");

            l.CheckboxLabeled("Flat incident selection", ref Settings.flattenIncidentWeights,
                "Each permitted incident in a category gets the same probability. The base " +
                "chance value, the population weight and the recent event weight have no " +
                "effect. Incidents that the game disables stay disabled.");

            l.GapLine();

            l.Label("Distribution");
            if (l.RadioButton("Log-uniform. Each order of magnitude has the same probability.",
                    Settings.distribution == PointsDistribution.LogUniform))
            {
                Settings.distribution = PointsDistribution.LogUniform;
            }
            if (l.RadioButton("Uniform. Each point value has the same probability. This is very difficult.",
                    Settings.distribution == PointsDistribution.Uniform))
            {
                Settings.distribution = PointsDistribution.Uniform;
            }
            if (l.RadioButton("Tiered. Select a tier, then select a value in that tier.",
                    Settings.distribution == PointsDistribution.Tiered))
            {
                Settings.distribution = PointsDistribution.Tiered;
            }

            if (Settings.distribution == PointsDistribution.Tiered)
            {
                Settings.tierCount = (int)l.SliderLabeled(
                    "Tiers: " + Settings.tierCount, Settings.tierCount, 2f, 10f);
            }

            l.GapLine();

            Settings.minPoints = l.SliderLabeled(
                "Minimum points: " + Settings.minPoints.ToString("F0"), Settings.minPoints,
                1f, 2000f, 0.5f,
                "This is the smallest event that the storyteller can select. The game floor is 35.");

            Settings.maxPoints = l.SliderLabeled(
                "Maximum points: " + Settings.maxPoints.ToString("F0"), Settings.maxPoints,
                100f, RandyActualCore.EngineMaxPoints, 0.5f,
                "This is the largest event that the storyteller can select. The game ceiling is 10000.");

            if (Settings.maxPoints <= Settings.minPoints)
            {
                Settings.maxPoints = Settings.minPoints + 1f;
            }

            l.GapLine();

            l.Label("Expected share of rolls:");
            Text.Font = GameFont.Tiny;
            DrawBand(l, "very low", 35f, 100f);
            DrawBand(l, "low", 100f, 300f);
            DrawBand(l, "medium", 300f, 1000f);
            DrawBand(l, "high", 1000f, 3000f);
            DrawBand(l, "very high", 3000f, 10000f);
            Text.Font = GameFont.Small;

            l.Gap();
            l.CheckboxLabeled("Write each roll to the log", ref Settings.logRolls,
                "This is for diagnosis. The mod writes each point value to the log.");

            l.End();
        }

        private static void DrawBand(Listing_Standard l, string name, float lo, float hi)
        {
            float share = RandyActualCore.PredictedShare(lo, hi);
            l.Label(string.Format("   {0,-11} {1,5:F0} to {2,-5:F0}   {3,5:F1} %", name, lo, hi, share * 100f));
        }
    }
}
