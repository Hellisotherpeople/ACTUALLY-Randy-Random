using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RandyActual;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

public class ProbeWorker : IncidentWorker
{
    public static int Duration;
    protected override bool CanFireNowSub(IncidentParms parms) => parms.points != 13;
    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        Duration = GameConditionMaker.MakeCondition(GameConditionDefOf.PsychicSoothe, 1234).Duration;
        return true;
    }
}
public class ProbeComponent : GameComponent
{
    private bool ran;
    private int uiFrame;
    private void CaptureUI()
    {
        uiFrame++;
        var mod = LoadedModManager.GetMod<RandyActualMod>();
        if (uiFrame == 1) { Find.TickManager.Pause(); Find.WindowStack.Add(new Dialog_ModSettings(mod)); }
        if (uiFrame == 30 || uiFrame == 70 || uiFrame == 110)
        {
            int tab = uiFrame == 30 ? 1 : uiFrame == 70 ? 2 : 3;
            AccessTools.Field(typeof(RandyActualMod), "tab").SetValue(mod, tab);
            AccessTools.Field(typeof(RandyActualMod), "scroll").SetValue(mod, Vector2.zero);
        }
        if (uiFrame == 50 || uiFrame == 90)
            AccessTools.Field(typeof(RandyActualMod), "scroll").SetValue(mod, new Vector2(0, uiFrame == 50 ? 900 : 300));
        if (uiFrame == 20 || uiFrame == 40 || uiFrame == 60 || uiFrame == 80 || uiFrame == 100 || uiFrame == 120)
            ScreenCapture.CaptureScreenshot(Path.Combine(GenFilePaths.SaveDataFolderPath, "settings-" + uiFrame + ".png"));
        if (uiFrame == 140) { File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "ui-done.txt"), "UI captures complete"); ran = true; }
    }
    private readonly List<string> results = new List<string>();
    public ProbeComponent(Game game) { }
    private void Check(bool condition, string text)
    {
        if (!condition) throw new Exception(text);
        results.Add("PASS " + text);
        Log.Message("[RANDY TEST] PASS " + text);
    }
    public override void GameComponentUpdate()
    {
        if (ran || Find.CurrentMap == null || !GenFilePaths.SaveDataFolderPath.Contains("RandyActual-test")) return;
        if (GenFilePaths.SaveDataFolderPath.EndsWith("-ui")) { CaptureUI(); return; }
        ran = true;
        try { Run(); results.Add("ALL RUNTIME TESTS PASSED"); }
        catch (Exception ex) { results.Add("FAIL " + ex); Log.Error("[RANDY TEST] " + ex); }
        File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath, "results.txt"), results);
        Environment.Exit(results.Last() == "ALL RUNTIME TESTS PASSED" ? 0 : 1);
    }
    private void Run()
    {
        Map map = Find.CurrentMap;
        var s = RandyActualMod.Settings;
        s.enabled = true;
        s.applyToAllStorytellers = true;
        Check(Harmony.GetPatchInfo(AccessTools.Method(typeof(QuestGen_Rewards), "GiveRewards")).Owners.Contains("lain.randyactual"), "reward patches installed");
        Check(Harmony.GetPatchInfo(AccessTools.Method(typeof(IncidentWorker_FarmAnimalsWanderIn), "TryExecuteWorker")).Owners.Contains("lain.randyactual"), "quantity transpilers installed");
        s.minPoints = s.maxPoints = 10000;
        Check(StorytellerUtility.DefaultThreatPointsNow(map) == 10000, "equal minimum/maximum points supported");
        s.randomThreatPoints = false;
        Check(StorytellerUtility.DefaultThreatPointsNow(map) != 10000, "threat randomization can be disabled");
        s.randomThreatPoints = true;
        s.minPoints = s.maxPoints = 700;
        var questComp = Find.Storyteller.storytellerComps.OfType<StorytellerComp_RandomQuest>().First();
        var questParms = questComp.GenerateParms(IncidentCategoryDefOf.GiveQuest, Find.World);
        Check(questParms.points == 700 && (questParms.questScriptDef == null || questParms.questScriptDef.CanRun(questParms.points, Find.World)), "quest selection uses final point roll");
        Find.Storyteller.difficulty.threatScale = 5;
        Find.Storyteller.difficulty.questRewardValueFactor = 1.5f;
        Find.Storyteller.difficulty.raidLootPointsFactor = 2;
        Check(Find.Storyteller.difficulty.EffectiveQuestRewardValueFactor == 1.5f && Find.Storyteller.difficulty.EffectiveRaidLootPointsFactor == 2, "reward difficulty decoupling preserves explicit multipliers");
        s.decoupleRewardDifficulty = false;
        Check(Math.Abs(Find.Storyteller.difficulty.EffectiveQuestRewardValueFactor - .3f) < .001, "reward difficulty decoupling can be disabled");
        s.decoupleRewardDifficulty = true;
        Find.Storyteller.difficulty.questRewardValueFactor = 1;
        s.questRewards.min = s.questRewards.max = 5000;
        float total;
        var rewards = RewardsGenerator.Generate(new RewardsGeneratorParams { rewardValue = 20, thingRewardItemsOnly = true }, out total);
        Check(rewards.Count > 0 && total > 2500, "real quest item rewards use independent budget");
        s.questRewards.enabled = false;
        RewardsGenerator.Generate(new RewardsGeneratorParams { rewardValue = 500, thingRewardItemsOnly = true }, out total);
        Check(total < 1500, "reward budget toggle restores caller value");
        s.questRewards.enabled = true;
        s.cargo.min = s.cargo.max = 4000;
        var cargo = ThingSetMakerDefOf.ResourcePod.root.Generate();
        float cargoValue = cargo.Sum(t => t.MarketValue * t.stackCount);
        Check(cargoValue > 3800 && cargoValue <= 4040 && cargo.All(t => t.stackCount <= t.def.stackLimit), "real cargo exceeds old 600-silver limit with legal stacks");
        s.cargo.enabled = false;
        cargo = ThingSetMakerDefOf.ResourcePod.root.Generate();
        Check(cargo.Sum(t => t.MarketValue * t.stackCount) <= 640, "cargo toggle restores vanilla budget");
        s.cargo.enabled = true;

        var def = new IncidentDef { defName = "RandyTest", label = "Test", workerClass = typeof(ProbeWorker),
            category = IncidentCategoryDefOf.Misc, targetTags = new List<IncidentTargetTagDef>{ IncidentTargetTagDefOf.Map_PlayerHome },
            baseChance = 1, earliestDay = 9999, minRefireDays = 9999 };
        var p = new IncidentParms { target = map, points = 200 };
        map.StoryState.lastFireTicks[def] = Find.TickManager.TicksGame;
        Check(def.Worker.CanFireNow(p), "initial delay and repeat cooldown removed");
        p.points = 13;
        Check(!def.Worker.CanFireNow(p), "eligibility refreshed for different points within same tick");
        p.points = 200;
        def.allowedBiomes = new List<BiomeDef> { DefDatabase<BiomeDef>.AllDefsListForReading.First(b => b != map.Biome) };
        Check(!def.Worker.CanFireNow(p), "biome whitelist still excludes unsuitable incidents");
        def.allowedBiomes = null;
        def.disallowedBiomes = new List<BiomeDef> { map.Biome };
        Check(!def.Worker.CanFireNow(p), "biome blacklist still excludes unsuitable incidents");
        def.disallowedBiomes = null;
        s.removeInitialDelays = false;
        Check(!def.Worker.CanFireNow(p), "initial delay toggle restores vanilla restriction");
        s.removeInitialDelays = true;
        s.removeRefireCooldowns = false;
        Check(!def.Worker.CanFireNow(p), "repeat cooldown toggle restores vanilla restriction");
        s.removeRefireCooldowns = true;
        def.category = IncidentCategoryDefOf.ThreatBig;
        Find.Storyteller.difficulty.allowBigThreats = false;
        Check(!def.Worker.CanFireNow(p), "difficulty incident bans remain effective");
        Find.Storyteller.difficulty.allowBigThreats = true;
        def.category = IncidentCategoryDefOf.Misc;
        s.conditionDays.min = s.conditionDays.max = 2;
        def.Worker.TryExecute(p);
        Check(ProbeWorker.Duration == 120000, "incident condition duration randomized");
        Check(GameConditionMaker.MakeCondition(GameConditionDefOf.PsychicSoothe, 1234).Duration == 1234, "duration scope restored after incident");
        p.quest = new Quest();
        def.Worker.TryExecute(p);
        Check(ProbeWorker.Duration == 1234, "scripted quest condition durations preserved");
        p.quest = null;
        s.conditionDays.enabled = false;
        def.Worker.TryExecute(p);
        Check(ProbeWorker.Duration == 1234, "condition duration toggle restores vanilla");
        s.conditionDays.enabled = true;

        var comp = new StorytellerComp_OnOffCycle { props = new StorytellerCompProperties_OnOffCycle {
            incident = def, onDays = 1, offDays = 1, numIncidentsRange = new FloatRange(12,12), minSpacingDays = 9, minDaysPassed = 9999 } };
        var targets = new List<IIncidentTarget>{ map };
        s.eventRate = 10;
        int scheduled = 0, bursts = 0, empty = 0;
        for (int i = 0; i < 3000; i++)
        {
            int count = Find.Storyteller.MakeIncidentsForInterval(comp, targets).Count();
            scheduled += count;
            if (count > 1) bursts++;
            if (count == 0) empty++;
        }
        Check(scheduled > 2700 && scheduled < 3300 && bursts > 100 && empty > 100, "real scheduler has expected rate, bursts, silence, no cycle quota");
        s.eventRate = 0;
        Check(!Find.Storyteller.MakeIncidentsForInterval(comp, targets).Any(), "zero global rate stops events");
        s.eventRate = 1;
        s.mainRate = 0;
        Check(!Find.Storyteller.MakeIncidentsForInterval(comp, targets).Any(), "zero stream rate stops events");
        s.mainRate = 1;
        s.incidentWeights[def.defName] = 0;
        Check(RandyActualSelection.Weight(comp, def, map) == 0, "individual incident disable applies");
        s.incidentWeights.Clear();
        def.chanceFactorByPopulationCurve = new SimpleCurve { new CurvePoint(0,0), new CurvePoint(10000,0) };
        Check(RandyActualSelection.Weight(comp, def, map) == 1, "population-zero weight can be removed");
        s.ignorePopulationWeight = false;
        Check(RandyActualSelection.Weight(comp, def, map) == 0, "population bias toggle works");
        s.ignorePopulationWeight = true;
        def.baseChance = 0;
        Check(RandyActualSelection.Weight(comp, def, map) == 0, "explicit baseChance zero preserved");
        // These streams use biome weights rather than baseChance, which is
        // intentionally zero on vanilla disease and caravan incident definitions.
        s.eventRate = 10; s.diseaseRate = 10; s.caravanRate = 10;
        var diseaseComp = new StorytellerComp_Disease { props = new StorytellerCompProperties_Disease { category = IncidentCategoryDefOf.DiseaseHuman } };
        bool diseaseScheduled = false;
        for (int i = 0; i < 3000 && !diseaseScheduled; i++)
            diseaseScheduled = Find.Storyteller.MakeIncidentsForInterval(diseaseComp, targets).Any();
        Check(diseaseScheduled, "vanilla disease incidents with zero baseChance still schedule");
        var travelDef = new IncidentDef { defName = "RandyTestTravel", workerClass = typeof(ProbeWorker),
            category = IncidentCategoryDefOf.Misc, targetTags = new List<IncidentTargetTagDef>{ IncidentTargetTagDefOf.Map_PlayerHome },
            baseChance = 0, mtbDaysByBiome = new List<MTBByBiome>{ new MTBByBiome { biome = map.Biome, mtbDays = 1 } } };
        DefDatabase<IncidentDef>.Add(travelDef);
        var travelComp = new StorytellerComp_CategoryIndividualMTBByBiome { props = new StorytellerCompProperties_CategoryIndividualMTBByBiome { category = IncidentCategoryDefOf.Misc } };
        bool travelScheduled = false;
        for (int i = 0; i < 100 && !travelScheduled; i++)
            travelScheduled = Find.Storyteller.MakeIncidentsForInterval(travelComp, targets).Any(fi => fi.def == travelDef);
        Check(travelScheduled, "biome-scheduled incidents with zero baseChance still schedule");
        s.eventRate = s.diseaseRate = s.caravanRate = 1;
        s.animalCount.min = s.animalCount.max = 12;
        int animalsBefore = map.mapPawns.AllPawnsSpawned.Count(pawn => pawn.IsAnimal && pawn.Faction == Faction.OfPlayer);
        Check(DefDatabase<IncidentDef>.GetNamed("FarmAnimalsWanderIn").Worker.TryExecute(new IncidentParms { target = map, forced = true }), "farm animal incident executes");
        int animalsAfter = map.mapPawns.AllPawnsSpawned.Count(pawn => pawn.IsAnimal && pawn.Faction == Faction.OfPlayer);
        Check(animalsAfter - animalsBefore == 12, "real farm animal group exceeds vanilla cap using configured count");
        int thrumbosBefore = map.mapPawns.AllPawnsSpawned.Count(pawn => pawn.kindDef == PawnKindDefOf.Thrumbo);
        Check(DefDatabase<IncidentDef>.GetNamed("ThrumboPasses").Worker.TryExecute(new IncidentParms { target = map, forced = true }), "thrumbo incident executes");
        int thrumbosAfter = map.mapPawns.AllPawnsSpawned.Count(pawn => pawn.kindDef == PawnKindDefOf.Thrumbo);
        Check(thrumbosAfter - thrumbosBefore == 12, "real thrumbo group uses independent configured count");
        // All alternatives and retry attempts share the same quest reward roll.
        QuestGen.quest = new Quest();
        QuestGen.slate = new Slate();
        QuestGen.slate.Set("map", map);
        QuestGen.slate.Set("inSignal", "RandyTest.Signal");
        s.questRewards.min = s.questRewards.max = 5000;
        var choice = QuestGen_Rewards.GiveRewards(QuestGen.quest, new RewardsGeneratorParams { rewardValue = 20, thingRewardItemsOnly = true }, variants: 2);
        Check(choice != null && choice.choices.Count > 0 && choice.choices.All(c => c.rewards.OfType<Reward_Items>().Sum(r => r.items.Sum(t => t.MarketValue * t.stackCount)) > 2500), "actual quest alternatives use independent reward budget");
        QuestGen.quest = null;
        s.questRewards.min = 1234; s.questRewards.max = 5678;
        s.questRewards.distribution = PointsDistribution.Tiered; s.questRewards.tiers = 7;
        s.questRate = .35f; s.incidentWeights["RaidEnemy"] = .25f;
        string file = Path.Combine(GenFilePaths.SaveDataFolderPath, "settings-roundtrip.xml");
        Scribe.saver.InitSaving(file, "Settings"); s.ExposeData(); Scribe.saver.FinalizeSaving();
        var loaded = new RandyActualSettings();
        Scribe.loader.InitLoading(file); loaded.ExposeData(); Scribe.loader.FinalizeLoading();
        Check(loaded.questRewards.min == 1234 && loaded.questRewards.max == 5678 && loaded.questRewards.tiers == 7 &&
            loaded.questRewards.distribution == PointsDistribution.Tiered && loaded.questRate == .35f && loaded.incidentWeights["RaidEnemy"] == .25f,
            "settings and incident weights survive save/load");
        s.enabled = false;
        Check(StorytellerUtility.DefaultThreatPointsNow(map) != 700, "global switch restores vanilla points");
        Check(!def.Worker.CanFireNow(p), "global switch restores vanilla eligibility");
        Check(GameConditionMaker.MakeCondition(GameConditionDefOf.PsychicSoothe, 1234).Duration == 1234, "global switch restores duration behavior");
    }
}
