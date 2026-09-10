using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RandyActual
{
    /// <summary>
    /// All patching is done manually rather than with [HarmonyPatch] attributes.
    ///
    /// This is deliberate. RimWorld scans every type in every mod assembly via
    /// GenTypes.AllTypesWithAttribute, which calls Attribute.IsDefined. If 0Harmony is not
    /// loaded (user forgot the Harmony dependency, or launched outside Steam so Workshop
    /// content is unavailable), resolving a [HarmonyPatch] attribute throws TypeLoadException
    /// inside that parallel scan. RimWorld treats that as a fatal play-data error and
    /// silently RESETS THE USER'S ENTIRE MOD LIST to Core + DLCs.
    ///
    /// With no Harmony attributes on any type, that scan never touches HarmonyLib, and a
    /// missing Harmony degrades to a single caught error from this static constructor
    /// instead of nuking the player's mod configuration.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class RandyActualPatches
    {
        public const string HarmonyId = "lain.randyactual";

        static RandyActualPatches()
        {
            try
            {
                ApplyPatches();
            }
            catch (Exception e)
            {
                Log.Error("[ACTUALLY Randy Random] failed to apply patches: " + e);
            }
        }

        private static void ApplyPatches()
        {
            Harmony harmony = new Harmony(HarmonyId);
            try
            {

                // ---- 1. The primary seam -------------------------------------------------
                // Nearly all vanilla and modded content sizes threats through here, including
                // DefaultParmsNow, DefaultSiteThreatPointsNow, quest generation and raid
                // strategy selection. Replacing the return value discards, in one place:
                // PointsPerWealthCurve, PointsPerColonistByWealthCurve, the mech/subhuman/animal
                // wealth curves, adaptation (TotalThreatPointsFactor), difficulty.threatScale,
                // and pointsFactorFromDaysPassed.
                MethodInfo threatPoints = AccessTools.Method(
                    typeof(StorytellerUtility), nameof(StorytellerUtility.DefaultThreatPointsNow));
                Require(threatPoints, "StorytellerUtility.DefaultThreatPointsNow");
                harmony.Patch(threatPoints, postfix: Post(nameof(Postfix_DefaultThreatPointsNow)));

                // ---- 2. Flatten incident weighting --------------------------------------
                // IncidentChanceFinal is a non-virtual protected method on the base
                // StorytellerComp, so every comp -- vanilla or modded -- calls this exact
                // implementation. One patch covers all of them.
                MethodInfo chanceFinal = AccessTools.Method(
                    typeof(StorytellerComp), "IncidentChanceFinal",
                    new[] { typeof(IncidentDef), typeof(IIncidentTarget) });
                Require(chanceFinal, "StorytellerComp.IncidentChanceFinal");
                harmony.Patch(chanceFinal, postfix: Post(nameof(Postfix_IncidentChanceFinal)));

                // ---- 3. Cover modded GenerateParms overrides ----------------------------
                PatchGenerateParmsOverrides(harmony);
                RandyActualSelection.Apply(harmony);
                RandyActualRewards.Apply(harmony);
                Log.Message("[ACTUALLY Randy Random] 1.1: reward, quantity, selection and timing patches ready.");
            }
            catch
            {
                harmony.UnpatchAll(HarmonyId);
                throw;
            }
        }

        private static void Require(MethodBase m, string name)
        {
            if (m == null)
            {
                throw new MissingMethodException(
                    $"[ACTUALLY Randy Random] could not find {name}. RimWorld version may be unsupported.");
            }
        }

        private static HarmonyMethod Post(string name)
        {
            return new HarmonyMethod(typeof(RandyActualPatches), name) { priority = Priority.Last };
        }

        /// <summary>
        /// StorytellerComp.GenerateParms is virtual, so patching the base only intercepts
        /// comps that do not override it. Mods routinely override it, and some build
        /// IncidentParms without ever calling DefaultParmsNow, so walk every loaded
        /// StorytellerComp subclass and patch each override individually.
        /// </summary>
        private static void PatchGenerateParmsOverrides(Harmony harmony)
        {
            HarmonyMethod postfix = Post(nameof(Postfix_GenerateParms));
            Type[] sig = { typeof(IncidentCategoryDef), typeof(IIncidentTarget) };
            int patched = 0;
            int failed = 0;

            foreach (Type type in GenTypes.AllSubclasses(typeof(StorytellerComp)))
            {
                // Vanilla overrides already use DefaultThreatPointsNow. In particular,
                // RandomQuest selects a quest using those points; rerolling afterwards
                // makes its eligibility inconsistent with the generated quest.
                if (type.Assembly == typeof(StorytellerComp).Assembly || type.Assembly == typeof(RandyActualPatches).Assembly) continue;
                MethodInfo m;
                try
                {
                    m = type.GetMethod("GenerateParms",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                        BindingFlags.DeclaredOnly,
                        null, sig, null);
                }
                catch (Exception)
                {
                    continue;
                }

                if (m == null || m.IsAbstract || m.GetMethodBody() == null)
                {
                    continue;
                }

                try
                {
                    harmony.Patch(m, postfix: postfix);
                    patched++;
                }
                catch (Exception e)
                {
                    failed++;
                    Log.Warning($"[ACTUALLY Randy Random] could not patch {type.FullName}.GenerateParms: {e.Message}");
                }
            }

            Log.Message($"[ACTUALLY Randy Random] active. Patched {patched} StorytellerComp.GenerateParms override(s)" +
                        (failed > 0 ? $", {failed} failed" : "") + ".");
        }

        // ------------------------------------------------------------------ postfixes

        public static void Postfix_DefaultThreatPointsNow(ref float __result)
        {
            if (!RandyActualCore.Active || !RandyActualMod.Settings.randomThreatPoints)
            {
                return;
            }
            __result = RandyActualCore.RollPoints();
        }

        /// <summary>
        /// Recompute activation and preference weights separately so population bias
        /// can be removed without enabling an explicitly disabled incident.
        /// </summary>
        public static void Postfix_IncidentChanceFinal(StorytellerComp __instance, IncidentDef __0,
            IIncidentTarget __1, ref float __result)
        {
            if (RandyActualCore.Active) __result = RandyActualSelection.Weight(__instance, __0, __1);
        }

        /// <summary>
        /// Only rewrites points the comp actually intended to use, so comps that
        /// deliberately leave points unset are untouched. __0 is positional so this binds
        /// regardless of what a modder named the parameter.
        /// </summary>
        public static void Postfix_GenerateParms(IncidentCategoryDef __0, ref IncidentParms __result)
        {
            if (__result == null || !RandyActualCore.Active || !RandyActualMod.Settings.randomThreatPoints)
            {
                return;
            }
            if (__0 != null && !__0.needsParmsPoints)
            {
                return;
            }
            if (__result.points < 0f)
            {
                return;
            }
            __result.points = RandyActualCore.RollPoints();
        }
    }
}
