using System;
using RandyActual;

static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
const int n = 400000;
for (int shape = 0; shape < 3; shape++)
{
    var rng = new Random(391 + shape);
    var counts = new int[5];
    double[] boundaries = { 35, 100, 300, 1000, 3000, 10000 };
    for (int i = 0; i < n; i++)
    {
        double value = RandomMath.Sample(35, 10000, shape, 5, rng.NextDouble(), rng.NextDouble());
        Check(value >= 35 && value <= 10000, "Range escaped");
        for (int band = 0; band < 5; band++) if (value >= boundaries[band] && value < boundaries[band + 1]) counts[band]++;
    }
    double total = 0;
    for (int band = 0; band < 5; band++)
    {
        double predicted = RandomMath.Share(35, 10000, shape, 5, boundaries[band], boundaries[band + 1]);
        total += predicted;
        Check(Math.Abs(counts[band] / (double)n - predicted) < 0.004, "Distribution differs from preview");
    }
    Check(Math.Abs(total - 1) < 1e-10, "Shares do not sum to one");
    Check(RandomMath.Sample(10000, 10000, shape, 5, .3, .4) == 10000, "Fixed max-point range failed");
    Console.WriteLine($"PASS distribution {shape}: {n} samples, exact preview, fixed range");
}
foreach (double rate in new[] { 0.01, 0.5, 2.0 })
{
    var rng = new Random(903);
    double sum = 0, squares = 0;
    int empty = 0, bursts = 0;
    for (int i = 0; i < n; i++)
    {
        int count = RandomMath.EventCount(rate, rng.NextDouble);
        sum += count; squares += count * count;
        if (count == 0) empty++;
        if (count > 1) bursts++;
    }
    double mean = sum / n, variance = squares / n - mean * mean;
    Check(Math.Abs(mean - rate) < Math.Max(0.002, rate * 0.015), "Incorrect timing mean");
    Check(Math.Abs(variance - rate) < Math.Max(0.002, rate * 0.02), "Incorrect timing variance");
    Check(Math.Abs(empty / (double)n - Math.Exp(-rate)) < 0.004, "Incorrect probability of silence");
    Check(bursts > 0, "Multiple events impossible");
    Console.WriteLine($"PASS timing lambda={rate}: mean={mean:F5}, variance={variance:F5}, bursts={bursts}");
}
Check(RandomMath.EventCount(0, () => throw new Exception("Disabled stream consumed RNG")) == 0, "Zero rate failed");
Console.WriteLine("ALL MATH TESTS PASSED");
