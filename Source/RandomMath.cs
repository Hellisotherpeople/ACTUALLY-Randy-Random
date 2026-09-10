using System;

namespace RandyActual
{
    // Pure sampling math, also used by the standalone distribution tests.
    public static class RandomMath
    {
        public static double Sample(double min, double max, int distribution, int tiers, double u, double v)
        {
            if (max <= min) return min;
            u = Math.Max(0, Math.Min(1, u));
            v = Math.Max(0, Math.Min(1, v));
            if (distribution == 1) return min + (max - min) * u;
            if (distribution == 2)
            {
                tiers = Math.Max(2, Math.Min(20, tiers));
                int tier = Math.Min(tiers - 1, (int)(u * tiers));
                double lo = min * Math.Pow(max / min, (double)tier / tiers);
                double hi = min * Math.Pow(max / min, (double)(tier + 1) / tiers);
                return lo + (hi - lo) * v;
            }
            return min * Math.Pow(max / min, u);
        }

        public static double Share(double min, double max, int distribution, int tiers, double lo, double hi)
        {
            if (max <= min) return lo <= min && min < hi ? 1 : 0;
            lo = Math.Max(min, lo);
            hi = Math.Min(max, hi);
            if (hi <= lo) return 0;
            if (distribution == 1) return (hi - lo) / (max - min);
            if (distribution != 2) return Math.Log(hi / lo) / Math.Log(max / min);
            tiers = Math.Max(2, Math.Min(20, tiers));
            double share = 0;
            for (int i = 0; i < tiers; i++)
            {
                double a = min * Math.Pow(max / min, (double)i / tiers);
                double b = min * Math.Pow(max / min, (double)(i + 1) / tiers);
                share += Math.Max(0, Math.Min(hi, b) - Math.Max(lo, a)) / (b - a) / tiers;
            }
            return share;
        }

        // Exponential interarrival times summed inside a storyteller interval give
        // a Poisson count. This permits multiple events and has no overdue deadline.
        public static int EventCount(double expectedCount, Func<double> random)
        {
            if (expectedCount <= 0 || double.IsNaN(expectedCount)) return 0;
            expectedCount = Math.Min(expectedCount, 100);
            double elapsed = 0;
            int count = 0;
            while (true)
            {
                elapsed -= Math.Log(Math.Max(1e-12, Math.Min(1 - 1e-12, random())));
                if (elapsed > expectedCount) return count;
                count++;
            }
        }
    }
}
