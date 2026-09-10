using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RandyActual
{
    public class RandyActualSelection : StorytellerComp
    {
        public static void Apply(Harmony h)
        {
            Patch(h, typeof(StorytellerComp), "TrySelectRandomIncident", nameof(SelectIncident));
            Patch(h, typeof(StorytellerComp_RandomMain), "ChooseRandomCategory", nameof(SelectCategory));
            Patch(h, typeof(NaturalRandomQuestChooser), "ChooseNaturalRandomQuest", nameof(SelectQuest));
            h.Patch(AccessTools.Method(typeof(NaturalRandomQuestChooser), "GetNaturalRandomSelectionWeight"),
                postfix: Hook(nameof(QuestWeight)), transpiler: Hook(nameof(TimingFields)));
            h.Patch(AccessTools.Method(typeof(IncidentWorker), "CanFireNow"), prefix: Hook(nameof(ClearEligibilityCache)),
                transpiler: Hook(nameof(TimingFields)));
            h.Patch(AccessTools.Method(typeof(IncidentWorker), "FiredTooRecently"), postfix: Hook(nameof(Refire)));
            h.Patch(AccessTools.PropertyGetter(typeof(Storyteller), "QuestGiverTraderChanceNow"), postfix: Hook(nameof(TraderQuestChance)));
            h.Patch(AccessTools.Method(typeof(Storyteller), "MakeIncidentsForInterval", new[] { typeof(StorytellerComp), typeof(List<IIncidentTarget>) }),
                prefix: Hook(nameof(Schedule)));
        }
        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(RandyActualSelection), name);
        private static void Patch(Harmony h, System.Type type, string method, string patch) => h.Patch(AccessTools.Method(type, method), prefix: Hook(patch));

        public static float Weight(StorytellerComp source, IncidentDef def, IIncidentTarget target)
        {
            var s = RandyActualMod.Settings;
            float chance = def.Worker.BaseChanceThisGame;
            float contextual = def.Worker.ChanceFactorNow(target);
            if (chance <= 0 || contextual <= 0) return 0;
            chance = s.flattenIncidentWeights ? 1 : chance * contextual;
            if (!s.ignorePopulationWeight)
            {
                var helper = new RandyActualSelection { props = source.props };
                chance *= helper.IncidentChanceFactor_CurrentPopulation(def) * helper.IncidentChanceFactor_PopulationIntent(def);
            }
            if (!s.flattenIncidentWeights && !def.ShouldIgnoreRecentWeighting)
            {
                var recent = target.StoryState.RecentRandomIncidents;
                for (int i = 0; i < recent.Count; i++) if (recent[i] == def) chance *= QuestTuning.RecentStoryWeightFactors[i];
            }
            return chance * s.IncidentMultiplier(def);
        }

        public static bool SelectCategory(StorytellerComp_RandomMain __instance, IIncidentTarget __0,
            List<IncidentCategoryDef> __1, ref IncidentCategoryDef __result)
        {
            if (!RandyActualCore.Active || !RandyActualMod.Settings.flattenCategoryWeights) return true;
            var p = (StorytellerCompProperties_RandomMain)__instance.props;
            // This path is used when vanilla timing is selected, so keep its deadline.
            if (!__1.Contains(IncidentCategoryDefOf.ThreatBig) &&
                Find.TickManager.TicksGame - __0.StoryState.LastThreatBigTick > 60000f * p.maxThreatBigIntervalDays)
                __result = IncidentCategoryDefOf.ThreatBig;
            else
                __result = p.categoryWeights.Where(c => c.weight > 0 && !__1.Contains(c.category))
                    .Select(c => c.category).RandomElementWithFallback();
            return false;
        }

        public static bool SelectIncident(StorytellerComp __instance, IEnumerable<IncidentDef> __0,
            ref IncidentDef __1, IIncidentTarget __2, ref bool __result)
        {
            if (!RandyActualCore.Active || !RandyActualMod.Settings.ignorePopulationWeight) return true;
            __1 = __0.RandomElementByWeightWithFallback(d => Weight(__instance, d, __2));
            __result = __1 != null;
            return false;
        }

        public static bool SelectQuest(float __0, IIncidentTarget __1, ref QuestScriptDef __result)
        {
            if (!RandyActualCore.Active || !RandyActualMod.Settings.ignorePopulationWeight) return true;
            __result = DefDatabase<QuestScriptDef>.AllDefsListForReading.Where(q => q.IsRootRandomSelected && q.CanRun(__0, __1))
                .RandomElementByWeightWithFallback(q => NaturalRandomQuestChooser.GetNaturalRandomSelectionWeight(q, __0, __1.StoryState));
            return false;
        }
        public static void QuestWeight(ref float __result)
        {
            if (RandyActualCore.Active && RandyActualMod.Settings.flattenQuestWeights && __result > 0) __result = 1;
        }
        public static int InitialDay(int original) => RandyActualCore.Active && RandyActualMod.Settings.removeInitialDelays ? 0 : original;
        public static float Cooldown(float original) => RandyActualCore.Active && RandyActualMod.Settings.removeRefireCooldowns ? 0 : original;
        public static int RescueGrace(int original) => RandyActualCore.Active && RandyActualMod.Settings.removeRefireCooldowns ? -1000000 : original;
        public static IEnumerable<CodeInstruction> TimingFields(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Ldfld || !(instruction.operand is FieldInfo field)) continue;
                if ((field.DeclaringType == typeof(IncidentDef) && field.Name == "earliestDay") ||
                    (field.DeclaringType == typeof(QuestScriptDef) && field.Name == "rootEarliestDay"))
                    yield return CodeInstruction.Call(typeof(RandyActualSelection), nameof(InitialDay));
                if (field.DeclaringType == typeof(QuestScriptDef) && field.Name == "minRefireDays")
                    yield return CodeInstruction.Call(typeof(RandyActualSelection), nameof(Cooldown));
                if (field.DeclaringType == typeof(GameEnder) && field.Name == "newWanderersCreatedTick")
                    yield return CodeInstruction.Call(typeof(RandyActualSelection), nameof(RescueGrace));
            }
        }
        public static void ClearEligibilityCache(ref int ___lastCheckCanRunTick)
        {
            // Vanilla caches by tick only, despite different targets/point rolls.
            if (RandyActualCore.Active) ___lastCheckCanRunTick = -1;
        }
        public static void Refire(ref bool __result)
        {
            if (RandyActualCore.Active && RandyActualMod.Settings.removeRefireCooldowns) __result = false;
        }
        public static void TraderQuestChance(ref float __result)
        {
            if (RandyActualCore.Active && RandyActualMod.Settings.randomTiming) __result = 0.15f;
        }
        public static bool Schedule(StorytellerComp __0, List<IIncidentTarget> __1, ref IEnumerable<FiringIncident> __result)
        {
            if (!RandyActualCore.Active) return true;
            var s = RandyActualMod.Settings;
            if (!s.removeInitialDelays && !s.randomTiming) return true;
            __result = RandyActualTiming.Schedule(__0, __1);
            return false;
        }
    }
}
