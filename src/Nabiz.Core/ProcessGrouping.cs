namespace Nabiz.Core;

public enum SortKey { Cpu, Ram, Gpu }
public sealed record ProcessUsage(string Name, double CpuPercent, double RamMb, double? GpuPercent);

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
            .Take(count).ToList();
}
