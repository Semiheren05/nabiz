namespace Nabiz.Core;

public enum Level { Normal, Yellow, Red }
public enum AlertMetric { Ping, CpuTemp, GpuTemp }

public sealed record Threshold(double Yellow, double Red)
{
    public bool IsValid => Yellow > 0 && Red > Yellow && double.IsFinite(Red);
    public Level LevelOf(double value) => value >= Red ? Level.Red : value >= Yellow ? Level.Yellow : Level.Normal;
}

/// <summary>Değer 10 sn kırmızıda kalınca bildirim ister, aynı değer için 5 dk içinde tekrarlamaz.</summary>
public sealed class AlertEngine
{
    static readonly TimeSpan Hold = TimeSpan.FromSeconds(10), Quiet = TimeSpan.FromMinutes(5);
    readonly Dictionary<AlertMetric, DateTimeOffset> redSince = [], notified = [];

    public bool Observe(AlertMetric metric, DateTimeOffset now, double? value, Threshold threshold)
    {
        if (value is null || threshold.LevelOf(value.Value) != Level.Red)
        {
            redSince.Remove(metric);
            return false;
        }

        redSince.TryAdd(metric, now);
        if (now - redSince[metric] < Hold) return false;
        if (notified.TryGetValue(metric, out var last) && now - last < Quiet) return false;
        notified[metric] = now;
        return true;
    }
}
