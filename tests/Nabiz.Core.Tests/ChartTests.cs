using Nabiz.Core.Games;
namespace Nabiz.Core.Tests;

public class ChartTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 21, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Dilimler_ve_digerleri()
    {
        var s = Shares.Of([("a", 20), ("b", 10), ("c", 5)], used: 50, capacity: 100, count: 2);
        Assert.Equal([0.2, 0.1, 0.2], s.Select(x => Math.Round(x, 6)));
    }

    [Fact]
    public void Toplam_halkayi_asamaz()
    {
        var s = Shares.Of([("a", 90), ("b", 60)], used: 40, capacity: 100, count: 5);
        Assert.Equal(1, s.Sum(), 6);
        Assert.Equal(0.6, s[0], 6);
        Assert.Equal(0, s[^1], 6);
    }

    [Theory]
    [InlineData(null, 100)]
    [InlineData(50.0, 0)]
    public void Okunamayan_toplamda_da_calisir(double? used, double capacity)
        => Assert.All(Shares.Of([("a", 10)], used, capacity, 5), x => Assert.InRange(x, 0, 1));

    [Theory]
    [InlineData(null, 100)]
    [InlineData(24.0, 50)]
    [InlineData(84.0, 100)]
    [InlineData(100.0, 100)]
    [InlineData(101.0, 250)]
    [InlineData(940.0, 1000)]
    [InlineData(9000.0, 10000)]
    [InlineData(20000.0, 20000)]
    public void Hiz_kadraninin_ust_siniri(double? mbps, double expected) => Assert.Equal(expected, Gauge.SpeedMax(mbps));

    [Fact]
    public void Zaman_cizgisinde_yalniz_aradaki_olaylar_durur()
        => Assert.Equal([0, 0.5, 1], Gauge.Marks([T0.AddHours(-2), T0.AddHours(-1), T0.AddMinutes(-30), T0, T0.AddMinutes(1)], T0.AddHours(-1), T0));

    [Fact] public void Bos_aralikta_isaret_olmaz() => Assert.Empty(Gauge.Marks([T0], T0, T0));

    static GameReport Report(DateTimeOffset? end, params double[] minutes) => new("x", "Oyun", T0, 600, 100, 50, 60, null, minutes.Length,
        [.. minutes.Select(m => new ReportEvent(T0.AddMinutes(m), "x"))], [], End: end);

    [Fact] public void Takilmalar_oyun_halkasinda() => Assert.Equal([0.25, 0.5], Report(T0.AddMinutes(20), 5, 10).HitchMarks());

    [Fact]
    public void Halkada_butun_takilmalar_durur_dususler_durmaz()
    {
        var r = Report(T0.AddMinutes(10), 5) with { HitchTimes = [T0.AddMinutes(1), T0.AddMinutes(9)] };
        Assert.Equal([0.1, 0.9], r.HitchMarks());
        var old = Report(T0.AddMinutes(10), 5) with { Hitches = [new(T0.AddMinutes(2), "FPS düştü: x"), new(T0.AddMinutes(5), "x")] };
        Assert.Equal([0.5], old.HitchMarks()); // eski raporda düşüşler metinden ayrılır
    }

    /// <summary>Eski raporlarda bitiş yok: oynanan süre, gerekiyorsa son olay kullanılır.</summary>
    [Fact]
    public void Bitisi_olmayan_eski_rapor()
    {
        Assert.Equal([0.5], Report(null, 5).HitchMarks());
        Assert.Equal([0.25, 1], Report(null, 5, 20).HitchMarks());
    }
}
