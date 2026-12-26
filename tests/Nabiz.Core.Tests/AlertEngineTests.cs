using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class AlertEngineTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 20, 0, 0, TimeSpan.Zero);
    static readonly Threshold T = new(75, 83);
    readonly AlertEngine e = new();

    bool At(double sec, double? v, AlertMetric m = AlertMetric.GpuTemp) => e.Observe(m, T0.AddSeconds(sec), v, T);

    [Fact]
    public void On_saniye_kirmizi_bildirir()
    {
        Assert.False(At(0, 83));
        Assert.False(At(9, 84));
        Assert.True(At(10, 84));
        Assert.False(At(11, 84));
    }

    [Theory]
    [InlineData(80d)]
    [InlineData(null)]
    public void Ara_verilirse_sure_sifirlanir(double? between)
    {
        At(0, 84); At(5, between); At(6, 84);
        Assert.False(At(15, 84));
        Assert.True(At(16, 84));
    }

    [Fact]
    public void Bes_dakika_icinde_tekrar_bildirmez()
    {
        At(0, 84);
        Assert.True(At(10, 84));
        Assert.False(At(309, 84));
        Assert.True(At(310, 84));
    }

    [Fact]
    public void Degerler_birbirini_etkilemez()
    {
        At(0, 84); Assert.True(At(10, 84));
        At(11, 95, AlertMetric.CpuTemp);
        Assert.True(At(21, 95, AlertMetric.CpuTemp));
    }

    [Theory]
    [InlineData(74.9, Level.Normal)]
    [InlineData(75, Level.Yellow)]
    [InlineData(83, Level.Red)]
    public void Renk(double v, Level l) => Assert.Equal(l, T.LevelOf(v));
}
