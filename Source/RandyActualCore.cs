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
            float min = Mathf.Clamp(s.minPoints, 1f, EngineMaxPoints);
            float max = Mathf.Clamp(s.maxPoints, min + 1f, EngineMaxPoints);

            float points;
            switch (s.distribution)
            {
                case PointsDistribution.Uniform:
                    points = Rand.Range(min, max);
                    break;

                case PointsDistribution.Tiered:
                    points = RollTiered(min, max, s.tierCount);
                    break;

                default:
                    points = RollLogUniform(min, max);
                    break;
            }

            points = Mathf.Clamp(points, min, max);

            if (s.logRolls)
            {
                Log.Message($"[ACTUALLY Randy Random] rolled {points:F0} pts ({s.distribution}, range {min:F0}-{max:F0})");
            }

            return points;
        }

        /// <summary>Equal probability mass per order of magnitude across [min, max].</summary>
        private static float RollLogUniform(float min, float max)
        {
            return min * Mathf.Pow(max / min, Rand.Value);
        }

        /// <summary>
        /// Split [min, max] into N log-equal tiers, pick a tier uniformly, then roll
        /// uniformly inside it. Guarantees each tier is exactly 1/N of all events.
        /// </summary>
        private static float RollTiered(float min, float max, int tiers)
        {
            if (tiers < 2)
            {
                tiers = 2;
            }
            int tier = Rand.Range(0, tiers);
            float ratio = max / min;
            float lo = min * Mathf.Pow(ratio, (float)tier / tiers);
            float hi = min * Mathf.Pow(ratio, (float)(tier + 1) / tiers);
            return Rand.Range(lo, hi);
        }

        /// <summary>Share of rolls landing in [lo, hi], for the settings-screen preview.</summary>
        public static float PredictedShare(float lo, float hi)
        {
            RandyActualSettings s = RandyActualMod.Settings;
            float min = Mathf.Clamp(s.minPoints, 1f, EngineMaxPoints);
            float max = Mathf.Clamp(s.maxPoints, min + 1f, EngineMaxPoints);

            lo = Mathf.Clamp(lo, min, max);
            hi = Mathf.Clamp(hi, min, max);
            if (hi <= lo)
            {
                return 0f;
            }

            if (s.distribution == PointsDistribution.Uniform)
            {
                return (hi - lo) / (max - min);
            }

            // Log-uniform and tiered share the same coarse-grained log-space density.
            float span = Mathf.Log(max / min);
            if (span <= 0f)
            {
                return 0f;
            }
            return Mathf.Log(hi / lo) / span;
        }
    }
}
