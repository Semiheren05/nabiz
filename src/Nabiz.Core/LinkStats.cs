namespace Nabiz.Core;

/// <summary>Bir hattın özeti: ortanca gecikme, dalgalanma ve kayıp oranı (0–1).</summary>
public sealed record LinkStats(double? MedianMs, double? JitterMs, double LossRatio)
{
    public static LinkStats From(IReadOnlyList<double?> samples)
    {
        if (samples.Count == 0) return new(null, null, 0);

        var ok = samples.OfType<double>().Order().ToArray();
        double? median = ok.Length == 0 ? null
            : ok.Length % 2 == 1 ? ok[ok.Length / 2]
            : (ok[ok.Length / 2 - 1] + ok[ok.Length / 2]) / 2;

        // Dalgalanma yalnızca art arda cevap gelen ölçümler arasında hesaplanır.
        var diffs = samples.Zip(samples.Skip(1))
            .Where(p => p.First.HasValue && p.Second.HasValue)
            .Select(p => Math.Abs(p.Second!.Value - p.First!.Value)).ToArray();

        return new(median, diffs.Length == 0 ? null : diffs.Average(),
            (double)(samples.Count - ok.Length) / samples.Count);
    }
}
