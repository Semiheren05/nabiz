using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public class StutterDetectorTests
{
    readonly StutterDetector d = new();
    double t;

    void One(double ms, double? gpu = null, bool counted = true) { d.Add(new(1, "a", t, ms, gpu), counted); t += ms; }
    void Run(double ms, double seconds, bool counted = true) { for (var end = t + seconds * 1000; t < end;) One(ms, ms / 2, counted); }
    IReadOnlyList<Hitch> All() => d.TakeFinished(double.PositiveInfinity);

    [Theory]
    [InlineData(7, 49, 0)] [InlineData(7, 51, 1)] [InlineData(33.3, 90, 0)] [InlineData(33.3, 101, 1)] [InlineData(7, 3001, 0)]
    public void Tek_uzun_kare(double normal, double slow, int expected)
    {
        Run(normal, 40); One(slow); Run(normal, 1);
        var all = All();
        Assert.Equal(expected, all.Count);
        if (expected == 1) Assert.Equal((HitchKind.Stutter, slow), (all[0].Kind, all[0].WorstFrameMs));
    }

    [Theory]
    [InlineData(4, 1)] [InlineData(6, 2)]
    public void Yakin_olaylar_birlesir(double gap, int expected)
    {
        Run(7, 40); One(60); Run(7, gap); One(80); Run(7, 1);
        Assert.Equal(expected, All().Count);
    }

    [Fact]
    public void Olay_5_saniye_gecmeden_verilmez()
    {
        Run(7, 40); One(60); Run(7, 4);
        Assert.Empty(d.TakeFinished(t));
        Run(7, 2);
        Assert.Single(d.TakeFinished(t));
        Assert.Empty(d.TakeFinished(t));
    }

    [Theory]
    [InlineData(0.55, 5, 1)] [InlineData(0.55, 2, 0)] [InlineData(0.65, 10, 0)]
    public void Fps_dususu(double ratio, double seconds, int expected)
    {
        Run(10, 70); Run(10 / ratio, seconds); Run(10, 2);
        var all = All();
        Assert.Equal(expected, all.Count);
        if (expected == 1) Assert.Equal(HitchKind.FpsDrop, all[0].Kind);
    }

    [Fact]
    public void Ilk_30_saniye_ve_sayilmayan_kareler_atlanir()
    {
        Run(7, 20); One(200); Run(7, 20);
        One(200, counted: false); Run(30, 5, counted: false); Run(7, 1);
        Assert.Empty(All());
    }

    [Fact]
    public void Ekran_karti_orani_yalniz_yavas_karelerden()
    {
        Run(7, 40); One(100, 90); Run(7, 1);
        Assert.Equal(0.9, Assert.Single(All()).GpuBusyRatio!.Value, 3);
        One(100); Run(7, 1);
        Assert.Null(Assert.Single(All()).GpuBusyRatio);
    }

    [Fact]
    public void Kalici_yeni_fps_duzeyi_dusus_degildir()
    {
        Run(2, 60); Run(7, 60); // menüden oyuna geçiş
        Assert.Empty(All());
        Run(12.5, 5); Run(7, 2); // yeni düzeye göre %56, sonra toparlanma
        Assert.Equal(HitchKind.FpsDrop, Assert.Single(All()).Kind);
    }

    [Fact]
    public void Dusus_toparlaninca_bildirilir()
    {
        Run(10, 70); Run(20, 8);
        Assert.Empty(All());
        Run(10, 2);
        var h = Assert.Single(All());
        Assert.InRange(h.EndMs - h.StartMs, 6000, 9000);
    }
}
