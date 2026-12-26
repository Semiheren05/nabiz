using System.Globalization;

namespace Nabiz.Core.Games;

public sealed record ReportEvent(DateTimeOffset Time, string Text);

public sealed record GameReport(string Id, string Game, DateTimeOffset Start, double PlayedSeconds,
    double? AverageFps, double? LowFps, double? MaxGpuTemp, double? MaxCpuTemp,
    int HitchCount, IReadOnlyList<ReportEvent> Hitches, IReadOnlyList<ReportEvent> NetworkEvents, int DropCount = 0,
    DateTimeOffset? End = null)
{
    const int Compared = 5;

    /// <summary>Takılmaların oyunun başından sonuna göre yeri (0-1).</summary>
    public IReadOnlyList<double> HitchMarks()
    {
        var end = End ?? Start.AddSeconds(PlayedSeconds);
        foreach (var h in Hitches) if (h.Time > end) end = h.Time;
        return Gauge.Marks(Hitches.Select(h => h.Time), Start, end);
    }

    public static string NewId(DateTimeOffset start) => start.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

    /// <summary>Aynı oyunun önceki 5 raporuyla karşılaştırır. Karşılaştıracak değer yoksa null döner.</summary>
    public string? CompareWith(IEnumerable<GameReport> all)
    {
        var older = all.Where(r => r.Game == Game && r.Start < Start).OrderByDescending(r => r.Start).Take(Compared).ToList();
        var parts = new List<string>();
        if (AverageFps - older.Average(r => r.AverageFps) is { } fps)
            parts.Add(Math.Round(fps) switch { > 0 and var d => $"FPS +{d}", < 0 and var d => $"FPS −{-d}", _ => "FPS aynı" });
        if (MaxGpuTemp - older.Average(r => r.MaxGpuTemp) is { } gpu)
            parts.Add(Math.Round(gpu) switch { > 0 and var d => $"GPU {d}° daha sıcak", < 0 and var d => $"GPU {-d}° daha serin", _ => "GPU aynı sıcaklıkta" });
        if (parts.Count == 0) return null;
        return $"{(older.Count == 1 ? "Son oyununa" : $"Son {older.Count} oyununa")} göre: {string.Join(", ", parts)}";
    }
}
