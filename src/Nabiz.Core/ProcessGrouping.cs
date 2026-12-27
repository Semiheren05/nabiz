namespace Nabiz.Core;

public enum SortKey { Cpu, Ram, Gpu }
public sealed record ProcessUsage(string Name, double CpuPercent, double RamMb, double? GpuPercent);

/// <summary>Program halkasının dilimleri.</summary>
public static class Shares
{
    /// <summary>İlk programların payları, en sonda da geri kalanlarınki. Toplam 1'i aşmaz.</summary>
    public static IReadOnlyList<double> Of(IEnumerable<(string Name, double Value)> top, double? used, double capacity, int count)
    {
        var shown = top.Take(count).Select(t => Math.Max(0, t.Value)).ToList();
        shown.Add(Math.Max(0, (used ?? 0) - shown.Sum()));
        // Programların belleği ayrı ayrı sayıldığı için toplamı kapasiteyi geçebilir.
        var whole = Math.Max(capacity, shown.Sum());
        return [.. shown.Select(v => whole > 0 ? v / whole : 0)];
    }
}

public static class ProcessGrouping
{
    /// <summary>Aynı adlı süreçleri toplar ve en çok kullananları döndürür.</summary>
    public static IReadOnlyList<ProcessUsage> Top(IEnumerable<ProcessUsage> all, SortKey key, int count = 10)
        => all.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProcessUsage(g.Key, g.Sum(p => p.CpuPercent), g.Sum(p => p.RamMb),
                g.Any(p => p.GpuPercent.HasValue) ? g.Sum(p => p.GpuPercent) : null))
            .OrderByDescending(p => key switch
            {
                SortKey.Ram => p.RamMb,
                SortKey.Gpu => p.GpuPercent ?? -1,
                _ => p.CpuPercent,
            })
            .ThenByDescending(p => p.RamMb)
            .Take(count).ToList();
}
