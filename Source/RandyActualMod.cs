using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RandyActual
{
    public class RandomRange : IExposable
    {
        public bool enabled = true;
        public float min = 100f, max = 10000f;
        public PointsDistribution distribution = PointsDistribution.LogUniform;
        public int tiers = 5;
        public RandomRange() { }
        public RandomRange(float min, float max) { this.min = min; this.max = max; }
        public float Roll(string label) => RandyActualCore.Roll(min, max, distribution, tiers, label);
        public void ExposeData()
        {
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref min, "min", 100f, forceSave: true);
            Scribe_Values.Look(ref max, "max", 10000f, forceSave: true);
            Scribe_Values.Look(ref distribution, "distribution", PointsDistribution.LogUniform);
            Scribe_Values.Look(ref tiers, "tiers", 5);
        }
    }

    public class RandyActualSettings : ModSettings
    {
        public bool enabled = true, applyToAllStorytellers, logRolls;
        public bool randomThreatPoints = true, flattenIncidentWeights = true, flattenQuestWeights = true;
        public bool flattenCategoryWeights = true, ignorePopulationWeight = true;
        public bool randomTiming = true, removeRefireCooldowns = true, removeInitialDelays = true;
        public bool decoupleRewardDifficulty = true;
        public PointsDistribution distribution = PointsDistribution.LogUniform;
        public float minPoints = 35f, maxPoints = 10000f;
        public int tierCount = 5;
        public RandomRange questRewards = new RandomRange(250, 30000);
        public RandomRange raidLoot = new RandomRange(35, 10000);
        public RandomRange cargo = new RandomRange(35, 10000);
        public RandomRange animalCount = new RandomRange(1, 30);
        public RandomRange chunkCount = new RandomRange(1, 20);
        public RandomRange conditionDays = new RandomRange(0.1f, 15);
        public float eventRate = 1, mainRate = 1, questRate = 1, diseaseRate = 1;
        public float caravanRate = 1, worldRate = 1, allyRate = 1, beaconRate = 1;
        public float positiveWeight = 1, negativeWeight = 1, neutralWeight = 1;
        public Dictionary<string, float> incidentWeights = new Dictionary<string, float>();
        private List<string> weightKeys;
        private List<float> weightValues;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref applyToAllStorytellers, "applyToAllStorytellers", false);
            Scribe_Values.Look(ref logRolls, "logRolls", false);
            Scribe_Values.Look(ref randomThreatPoints, "randomThreatPoints", true);
            Scribe_Values.Look(ref flattenIncidentWeights, "flattenIncidentWeights", true);
            Scribe_Values.Look(ref flattenQuestWeights, "flattenQuestWeights", true);
            Scribe_Values.Look(ref flattenCategoryWeights, "flattenCategoryWeights", true);
            Scribe_Values.Look(ref ignorePopulationWeight, "ignorePopulationWeight", true);
            Scribe_Values.Look(ref randomTiming, "randomTiming", true);
            Scribe_Values.Look(ref removeRefireCooldowns, "removeRefireCooldowns", true);
            Scribe_Values.Look(ref removeInitialDelays, "removeInitialDelays", true);
            Scribe_Values.Look(ref decoupleRewardDifficulty, "decoupleRewardDifficulty", true);
            // Keep the original XML keys so existing threat settings survive upgrading.
            Scribe_Values.Look(ref distribution, "distribution", PointsDistribution.LogUniform);
            Scribe_Values.Look(ref minPoints, "minPoints", 35f);
            Scribe_Values.Look(ref maxPoints, "maxPoints", 10000f);
            Scribe_Values.Look(ref tierCount, "tierCount", 5);
            Scribe_Deep.Look(ref questRewards, "questRewards");
            Scribe_Deep.Look(ref raidLoot, "raidLoot");
            Scribe_Deep.Look(ref cargo, "cargo");
            Scribe_Deep.Look(ref animalCount, "animalCount");
            Scribe_Deep.Look(ref chunkCount, "chunkCount");
            Scribe_Deep.Look(ref conditionDays, "conditionDays");
            questRewards = questRewards ?? new RandomRange(250, 30000);
            raidLoot = raidLoot ?? new RandomRange(35, 10000);
            cargo = cargo ?? new RandomRange(35, 10000);
            animalCount = animalCount ?? new RandomRange(1, 30);
            chunkCount = chunkCount ?? new RandomRange(1, 20);
            conditionDays = conditionDays ?? new RandomRange(0.1f, 15);
            Scribe_Values.Look(ref eventRate, "eventRate", 1f);
            Scribe_Values.Look(ref mainRate, "mainRate", 1f);
            Scribe_Values.Look(ref questRate, "questRate", 1f);
            Scribe_Values.Look(ref diseaseRate, "diseaseRate", 1f);
            Scribe_Values.Look(ref caravanRate, "caravanRate", 1f);
            Scribe_Values.Look(ref worldRate, "worldRate", 1f);
            Scribe_Values.Look(ref allyRate, "allyRate", 1f);
            Scribe_Values.Look(ref beaconRate, "beaconRate", 1f);
            Scribe_Values.Look(ref positiveWeight, "positiveWeight", 1f);
            Scribe_Values.Look(ref negativeWeight, "negativeWeight", 1f);
            Scribe_Values.Look(ref neutralWeight, "neutralWeight", 1f);
            Scribe_Collections.Look(ref incidentWeights, "incidentWeights", LookMode.Value, LookMode.Value,
                ref weightKeys, ref weightValues);
            incidentWeights = incidentWeights ?? new Dictionary<string, float>();
        }

        public float IncidentMultiplier(IncidentDef def)
        {
            float mood = def.letterDef == LetterDefOf.PositiveEvent ? positiveWeight :
                def.letterDef == LetterDefOf.NegativeEvent || def.letterDef == LetterDefOf.ThreatBig ||
                def.letterDef == LetterDefOf.ThreatSmall ? negativeWeight : neutralWeight;
            float individual;
            return RandyActualCore.FiniteClamp(mood, 0, 10, 1) *
                (incidentWeights.TryGetValue(def.defName, out individual) ?
                RandyActualCore.FiniteClamp(individual, 0, 10, 1) : 1);
        }
    }

    public class RandyActualMod : Mod
    {
        public static RandyActualSettings Settings;
        private Vector2 scroll;
        private float contentHeight = 2000;
        private int tab;
        private string filter = "";
        private readonly Dictionary<string, string> buffers = new Dictionary<string, string>();
        public RandyActualMod(ModContentPack content) : base(content) { Settings = GetSettings<RandyActualSettings>(); }
        public override string SettingsCategory() => "ACTUALLY Randy Random";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            string[] names = { "General", "Sizes & rewards", "Timing", "Event selection" };
            for (int i = 0; i < names.Length; i++)
                if (Widgets.ButtonText(new Rect(inRect.x + i * inRect.width / 4, inRect.y, inRect.width / 4 - 4, 30), names[i]))
                { tab = i; scroll = Vector2.zero; }
            Rect outer = new Rect(inRect.x, inRect.y + 42, inRect.width, inRect.height - 42);
            Widgets.BeginScrollView(outer, ref scroll, new Rect(0, 0, outer.width - 20, contentHeight));
            Listing_Standard l = new Listing_Standard();
            l.Begin(new Rect(0, 0, outer.width - 20, 100000));
            if (tab == 0) General(l);
            if (tab == 1) Sizes(l);
            if (tab == 2) Timing(l);
            if (tab == 3) Selection(l);
            contentHeight = l.CurHeight + 24;
            l.End();
            Widgets.EndScrollView();
        }

        private void General(Listing_Standard l)
        {
            l.CheckboxLabeled("Enable ACTUALLY Randy Random", ref Settings.enabled);
            l.CheckboxLabeled("Apply to every storyteller", ref Settings.applyToAllStorytellers);
            l.Label("Settings apply to future events. Each size or reward control can be switched off independently. " +
                "Equal minimum and maximum gives a fixed value. Changes take effect without restarting.");
            l.GapLine();
            l.CheckboxLabeled("Keep threat difficulty from reducing rewards and raid loot", ref Settings.decoupleRewardDifficulty,
                "Removes the hidden division by threat scale. The explicit quest reward and raid loot difficulty sliders still work.");
            l.CheckboxLabeled("Log random rolls and scheduled events", ref Settings.logRolls);
            l.GapLine();
            l.Label("Coverage: storyteller events, quest reward budgets, raid loot budgets, cargo pods, farm animals, " +
                "thrumbo groups, ship chunks, and temporary game conditions caused by incidents. " +
                "Event selection includes compatible modded incidents. Scripted quest stages and their deadlines keep their rules. " +
                "Economy, crafting, combat, pawn skills, and mods with their own event engines keep their own settings.");
        }

        private void Sizes(Listing_Standard l)
        {
            l.CheckboxLabeled("Random threat points", ref Settings.randomThreatPoints);
            if (Settings.randomThreatPoints)
                Range(l, "threat", ref Settings.minPoints, ref Settings.maxPoints, ref Settings.distribution, ref Settings.tierCount, 1, 10000);
            Range(l, "Quest reward value (silver)", Settings.questRewards, 1, 1000000);
            Range(l, "Raid loot budget (points)", Settings.raidLoot, 1, 10000);
            Range(l, "Cargo pod value (silver)", Settings.cargo, 1, 1000000);
            Range(l, "Farm animal / thrumbo group count", Settings.animalCount, 1, 200);
            Range(l, "Ship chunk count", Settings.chunkCount, 1, 100);
            Range(l, "Incident condition duration (days)", Settings.conditionDays, 0.001f, 600);
            l.Label("Reward and loot rolls are independent of threat size. Item values are budgets: available items and " +
                "stack sizes can affect the actual total. Animal and chunk counts are rounded to whole numbers.");
        }

        private void Range(Listing_Standard l, string label, RandomRange range, float floor, float ceiling)
        {
            l.GapLine();
            l.CheckboxLabeled("Randomize " + label, ref range.enabled);
            if (range.enabled) Range(l, label, ref range.min, ref range.max, ref range.distribution, ref range.tiers, floor, ceiling);
        }

        private void Range(Listing_Standard l, string key, ref float min, ref float max,
            ref PointsDistribution distribution, ref int tiers, float floor, float ceiling)
        {
            Number(l, key + " minimum", ref min, floor, ceiling);
            Number(l, key + " maximum", ref max, floor, ceiling);
            if (max < min) { max = min; buffers.Remove(key + " maximum"); }
            if (l.RadioButton("Log-uniform: equal chance per order of magnitude", distribution == PointsDistribution.LogUniform)) distribution = PointsDistribution.LogUniform;
            if (l.RadioButton("Uniform: equal chance across the whole range", distribution == PointsDistribution.Uniform)) distribution = PointsDistribution.Uniform;
            if (l.RadioButton("Tiered: equal chance per size band, then uniform within it", distribution == PointsDistribution.Tiered)) distribution = PointsDistribution.Tiered;
            if (distribution == PointsDistribution.Tiered) tiers = Mathf.RoundToInt(l.SliderLabeled("Bands: " + tiers, tiers, 2, 20));
        }

        private void Number(Listing_Standard l, string label, ref float value, float min, float max)
        {
            string buffer;
            if (!buffers.TryGetValue(label, out buffer)) buffer = value.ToString();
            l.TextFieldNumericLabeled(label + ": ", ref value, ref buffer, min, max);
            buffers[label] = buffer;
        }

        private void Rate(Listing_Standard l, string label, ref float value)
        {
            value = Mathf.Round(l.SliderLabeled(label + ": " + value.ToString("F2") + "x", value, 0, 10) * 100) / 100;
        }

        private void Timing(Listing_Standard l)
        {
            l.CheckboxLabeled("Randomize storyteller timing", ref Settings.randomTiming);
            l.Label("Independent random arrivals: bursts and long quiet stretches are possible. No required number of events " +
                "per cycle, no forced raid deadline, no minimum spacing. At 1x, each stream keeps its nominal average rate. " +
                "The game checks every 1,000 ticks (24 in-game minutes), and a check can produce multiple events.");
            l.CheckboxLabeled("Remove incident and random quest repeat cooldowns", ref Settings.removeRefireCooldowns);
            l.CheckboxLabeled("Remove initial day delays", ref Settings.removeInitialDelays);
            l.Label("These two switches also work with vanilla timing. Difficulty bans, scenario bans, DLC requirements, " +
                "and conditions needed for an event to work still apply.");
            if (!Settings.randomTiming) return;
            l.GapLine();
            Rate(l, "All streams", ref Settings.eventRate);
            Rate(l, "Main colony events", ref Settings.mainRate);
            Rate(l, "Quest offers", ref Settings.questRate);
            Rate(l, "Human and animal diseases", ref Settings.diseaseRate);
            Rate(l, "Caravan and temporary map events", ref Settings.caravanRate);
            Rate(l, "World events", ref Settings.worldRate);
            Rate(l, "Friendly aid", ref Settings.allyRate);
            Rate(l, "Raid beacon threats", ref Settings.beaconRate);
            l.Label("0x stops that stream. 2x doubles its average rate. Ineligible events can reduce the actual rate. " +
                "Triggered rescues and accepted quest scripts retain their scheduled actions.");
        }

        private void Selection(Listing_Standard l)
        {
            l.CheckboxLabeled("Equal incident weights within categories", ref Settings.flattenIncidentWeights);
            l.CheckboxLabeled("Equal category weights for main events", ref Settings.flattenCategoryWeights);
            l.CheckboxLabeled("Equal eligible random quest weights", ref Settings.flattenQuestWeights);
            l.CheckboxLabeled("Remove population bias from incident and quest selection", ref Settings.ignorePopulationWeight);
            l.Label("Multipliers below apply after base weights. 0 disables selection; 1 leaves the weight unchanged. " +
                "Positive/negative classification uses the incident's letter type. Direct scripted events keep their rules.");
            Rate(l, "Positive events", ref Settings.positiveWeight);
            Rate(l, "Negative events and threats", ref Settings.negativeWeight);
            Rate(l, "Neutral events", ref Settings.neutralWeight);
            l.GapLine();
            l.Label("Individual incident multipliers (including loaded mods)");
            filter = l.TextEntry(filter);
            if (l.ButtonText("Reset individual incident multipliers")) Settings.incidentWeights.Clear();
            foreach (IncidentDef def in DefDatabase<IncidentDef>.AllDefsListForReading.OrderBy(d => d.defName))
            {
                string label = (def.label ?? def.defName) + " [" + def.defName + "]";
                if (filter.Length > 0 && label.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                float value;
                if (!Settings.incidentWeights.TryGetValue(def.defName, out value)) value = 1;
                Rate(l, label, ref value);
                if (value == 1) Settings.incidentWeights.Remove(def.defName);
                else Settings.incidentWeights[def.defName] = value;
            }
        }
    }
}
