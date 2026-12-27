using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class ProcessGroupingTests
{
    [Fact]
    public void Ayni_program_tek_satir()
    {
        var r = ProcessGrouping.Top([new("chrome", 1, 100, null), new("chrome", 2, 200, 5), new("chrome", 3, 300, 6), new("oyun", 50, 10, null)], SortKey.Ram);
        Assert.Equal([new("chrome", 6, 600, 11), new("oyun", 50, 10, null)], r);
    }

    [Fact]
    public void En_fazla_10_satir_ve_siralama()
    {
        var r = ProcessGrouping.Top(Enumerable.Range(1, 11).Select(i => new ProcessUsage($"p{i}", i, 0, 0)), SortKey.Cpu);
        Assert.Equal(10, r.Count);
        Assert.Equal("p11", r[0].Name);
    }

    [Fact]
    public void Gpu_degeri_olmayan_sona_gider()
        => Assert.Equal(["b", "a"], ProcessGrouping.Top([new("a", 9, 9, null), new("b", 1, 1, 0)], SortKey.Gpu).Select(p => p.Name));

    [Fact]
    public void Esitlikte_cok_ram_kullanan_once_gelir()
        => Assert.Equal(["c", "b", "a"], ProcessGrouping.Top([new("a", 0, 10, null), new("b", 0, 300, null), new("c", 1, 5, null)], SortKey.Cpu).Select(p => p.Name));
}
