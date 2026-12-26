using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public class FrameStatsTests
{
    [Fact]
    public void Ortalama_ve_yuzde_bir_dusuk()
    {
        var s = new FrameStats();
        for (var i = 0; i < 990; i++) s.Add(10);
        for (var i = 0; i < 10; i++) s.Add(50);
        Assert.Equal(1000 / 10.4, s.AverageFps!.Value, 2);
        Assert.Equal(20, s.LowFps!.Value, 1);
        Assert.Equal(10.4, s.Seconds, 3);
    }

    [Fact]
    public void Kare_yoksa_deger_yok()
    {
        var s = new FrameStats();
        Assert.Null(s.AverageFps);
        Assert.Null(s.LowFps);
    }

    static void Feed(LiveFps live, string chain, double frameMs, double from, double to)
    {
        for (var t = from; t < to; t += frameMs) live.Add(new(1, chain, t, frameMs, null));
    }

    [Fact]
    public void Iki_goruntu_zinciri_toplanmaz()
    {
        var live = new LiveFps();
        Feed(live, "yan", 1000 / 60.0, 0, 3000);
        Feed(live, "oyun", 1000 / 144.0, 0, 3000);
        Assert.Equal("oyun", live.MainSwapChain);
        Assert.InRange(live.Fps(3000)!.Value, 143, 145);
    }

    [Fact]
    public void Satirlar_gec_gelince_fps_dusmez_uzun_sure_gelmezse_gizlenir()
    {
        var live = new LiveFps();
        Feed(live, "oyun", 10, 0, 3000);
        Assert.Equal(100, live.Fps(4900)!.Value, 0);
        Assert.Null(live.Fps(7100));
        Assert.Null(new LiveFps().Fps(0));
    }

    [Fact]
    public void Tek_duraklama_goruntu_zincirini_degistirmez()
    {
        var live = new LiveFps();
        const double ms = 1000 / 60.0;
        for (var t = 0.0; t < 60_000; t += ms)
        {
            if (t is < 30_000 or > 31_500) live.Add(new(1, "oyun", t, ms, null));
            if (t > 100) live.Add(new(1, "yan", t, ms, null));
        }
        Assert.Equal("oyun", live.MainSwapChain);
    }
}
