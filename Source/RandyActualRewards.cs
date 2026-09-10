using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace RandyActual
{
    public static class RandyActualRewards
    {
        [ThreadStatic] private static int rewardDepth;
        [ThreadStatic] private static IncidentParms incident;
        public static void Apply(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(QuestGen_Rewards), "GiveRewards"), prefix: Hook(nameof(BeginRewards)), finalizer: Hook(nameof(EndRewards)));
            h.Patch(AccessTools.Method(typeof(RewardsGenerator), "DoGenerate"), prefix: Hook(nameof(RewardBudget)));
            h.Patch(AccessTools.Method(typeof(IncidentWorker_RaidEnemy), "GenerateRaidLoot"), prefix: Hook(nameof(RaidLoot)));
            h.Patch(AccessTools.PropertyGetter(typeof(Difficulty), "EffectiveQuestRewardValueFactor"), postfix: Hook(nameof(RewardFactor)));
            h.Patch(AccessTools.PropertyGetter(typeof(Difficulty), "EffectiveRaidLootPointsFactor"), postfix: Hook(nameof(LootFactor)));
            h.Patch(AccessTools.Method(typeof(ThingSetMaker_ResourcePod), "Generate", new[] { typeof(ThingSetMakerParams), typeof(List<Thing>) }), prefix: Hook(nameof(Cargo)));
            h.Patch(AccessTools.Method(typeof(IncidentWorker), "TryExecute"), prefix: Hook(nameof(BeginIncident)), finalizer: Hook(nameof(EndIncident)));
            h.Patch(AccessTools.Method(typeof(GameConditionMaker), "MakeCondition"), prefix: Hook(nameof(ConditionDuration)));
            h.Patch(AccessTools.Method(typeof(IncidentWorker_FarmAnimalsWanderIn), "TryExecuteWorker"), transpiler: Hook(nameof(AnimalCount)));
            h.Patch(AccessTools.Method(typeof(IncidentWorker_ThrumboPasses), "TryExecuteWorker"), transpiler: Hook(nameof(AnimalCount)));
            h.Patch(AccessTools.PropertyGetter(typeof(IncidentWorker_ShipChunkDrop), "RandomCountToDrop"), postfix: Hook(nameof(ChunkCount)));
        }
        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(RandyActualRewards), name);
        private static bool Active => RandyActualCore.Active;
        private static bool UnscriptedIncident => incident != null && incident.quest == null;

        public static void BeginRewards(ref RewardsGeneratorParams parms, ref bool? useDifficultyFactor,
            ref float? overridePopulationIntent, out int __state)
        {
            __state = rewardDepth;
            if (!Active) return;
            rewardDepth++;
            var s = RandyActualMod.Settings;
            if (s.questRewards.enabled)
            {
                parms.rewardValue = s.questRewards.Roll("quest reward silver");
                if (useDifficultyFactor ?? true) parms.rewardValue *= Find.Storyteller.difficulty.EffectiveQuestRewardValueFactor;
                // Roll once per offered set of alternatives, never during retries.
                useDifficultyFactor = false;
            }
            if (s.ignorePopulationWeight) overridePopulationIntent = 1f;
        }
        public static void EndRewards(int __state) { rewardDepth = __state; }
        public static void RewardBudget(ref RewardsGeneratorParams parms)
        {
            if (!Active) return;
            var s = RandyActualMod.Settings;
            if (s.questRewards.enabled)
            {
                if (rewardDepth == 0 && parms.rewardValue > 0) parms.rewardValue = s.questRewards.Roll("reward silver") * Find.Storyteller.difficulty.EffectiveQuestRewardValueFactor;
                // The vanilla 250-silver floor must not erase deliberately tiny rewards.
                parms.minGeneratedRewardValue = Mathf.Min(parms.minGeneratedRewardValue, parms.rewardValue);
            }
            if (s.ignorePopulationWeight) parms.populationIntent = 1;
        }
        public static void RaidLoot(ref float raidLootPoints)
        {
            if (Active && RandyActualMod.Settings.raidLoot.enabled) raidLootPoints = RandyActualMod.Settings.raidLoot.Roll("raid loot points");
        }
        public static void RewardFactor(Difficulty __instance, ref float __result)
        {
            if (Active && RandyActualMod.Settings.decoupleRewardDifficulty) __result = __instance.questRewardValueFactor;
        }
        public static void LootFactor(Difficulty __instance, ref float __result)
        {
            if (Active && RandyActualMod.Settings.decoupleRewardDifficulty) __result = __instance.raidLootPointsFactor;
        }
        public static bool Cargo(List<Thing> outThings)
        {
            if (!Active || !RandyActualMod.Settings.cargo.enabled) return true;
            ThingDef def = ThingSetMaker_ResourcePod.RandomPodContentsDef();
            float budget = RandyActualMod.Settings.cargo.Roll("cargo pod silver");
            for (int i = 0; i < 4096 && budget > 0; i++)
            {
                Thing thing = ThingMaker.MakeThing(def, GenStuff.RandomStuffByCommonalityFor(def));
                float value = Mathf.Max(0.01f, thing.GetStatValue(StatDefOf.MarketValue));
                if (budget < value && outThings.Count > 0) { thing.Destroy(); break; }
                thing.stackCount = Mathf.Clamp(Mathf.FloorToInt(budget / value), 1, Mathf.Max(1, def.stackLimit));
                outThings.Add(thing);
                budget -= thing.stackCount * value;
            }
            return false;
        }
        public static void BeginIncident(IncidentParms __0, out IncidentParms __state)
        {
            __state = incident;
            incident = __0;
        }
        public static void EndIncident(IncidentParms __state) { incident = __state; }
        public static void ConditionDuration(ref int duration)
        {
            if (Active && UnscriptedIncident && duration > 0 && RandyActualMod.Settings.conditionDays.enabled)
                duration = Mathf.Max(1, Mathf.RoundToInt(RandyActualMod.Settings.conditionDays.Roll("condition days") * 60000));
        }
        public static int RollAnimalCount(int original)
        {
            return Active && UnscriptedIncident && RandyActualMod.Settings.animalCount.enabled ?
                Mathf.Clamp(Mathf.RoundToInt(RandyActualMod.Settings.animalCount.Roll("animal count")), 1, 200) : original;
        }
        public static IEnumerable<CodeInstruction> AnimalCount(IEnumerable<CodeInstruction> instructions)
        {
            var clamp = AccessTools.Method(typeof(Mathf), "Clamp", new[] { typeof(int), typeof(int), typeof(int) });
            int matches = 0;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.Calls(clamp))
                {
                    matches++;
                    yield return CodeInstruction.Call(typeof(RandyActualRewards), nameof(RollAnimalCount));
                }
            }
            if (matches != 1) throw new InvalidOperationException("Animal count patch expected exactly one integer clamp; found " + matches);
        }
        public static void ChunkCount(ref int __result)
        {
            if (Active && UnscriptedIncident && RandyActualMod.Settings.chunkCount.enabled)
                __result = Mathf.Clamp(Mathf.RoundToInt(RandyActualMod.Settings.chunkCount.Roll("ship chunk count")), 1, 100);
        }
    }
}
