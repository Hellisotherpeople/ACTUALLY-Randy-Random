using RimWorld;
using UnityEngine;
using Verse;

namespace RandyActual
{
    public enum PointsDistribution : byte
    {
        LogUniform = 0,
        Uniform = 1,
        Tiered = 2
    }

    [DefOf]
    public static class RandyActualDefOf
    {
        public static StorytellerDef RandyActual;

        static RandyActualDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(RandyActualDefOf));
        }
    }

    /// <summary>
    /// The whole point of the mod lives here: a threat-points value that is a function of
    /// nothing except the RNG. No wealth, no pawn count, no days passed, no adaptation,
    /// no difficulty threatScale.
    /// </summary>
    public static class RandyActualCore
    {
        /// <summary>Engine floor. StorytellerUtility.GlobalPointsMinRangeFloor.</summary>
        public const float EngineMinPoints = 35f;

        /// <summary>Engine ceiling. StorytellerUtility.GlobalPointsMax.</summary>
        public const float EngineMaxPoints = 10000f;

        public static bool Active
        {
            get
            {
                RandyActualSettings s = RandyActualMod.Settings;
                if (s == null || !s.enabled)
                {
                    return false;
                }
                Storyteller st = Find.Storyteller;
                if (st == null)
                {
                    return false;
                }
                if (s.applyToAllStorytellers)
                {
                    return true;
                }
                return st.def == RandyActualDefOf.RandyActual;
            }
        }

        public static float RollPoints()
        {
            RandyActualSettings s = RandyActualMod.Settings;
            return Roll(s.minPoints, s.maxPoints, s.distribution, s.tierCount, "points", EngineMaxPoints);
        }

        public static float Roll(float min, float max, PointsDistribution distribution, int tiers,
            string label, float ceiling = 1000000f)
        {
            min = FiniteClamp(min, 0.001f, ceiling, 1f);
            max = FiniteClamp(max, min, ceiling, min);
            float value = (float)RandomMath.Sample(min, max, (int)distribution, tiers, Rand.Value, Rand.Value);
            if (RandyActualMod.Settings.logRolls)
                Log.Message($"[ACTUALLY Randy Random] {label}: {value:F2} ({distribution}, {min}-{max})");
            return value;
        }

        public static float FiniteClamp(float value, float min, float max, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
        }

        public static float PredictedShare(float lo, float hi)
        {
            RandyActualSettings s = RandyActualMod.Settings;
            float min = FiniteClamp(s.minPoints, 0.001f, EngineMaxPoints, EngineMinPoints);
            float max = FiniteClamp(s.maxPoints, min, EngineMaxPoints, EngineMaxPoints);
            return (float)RandomMath.Share(min, max, (int)s.distribution, s.tierCount, lo, hi);
        }
    }
}
