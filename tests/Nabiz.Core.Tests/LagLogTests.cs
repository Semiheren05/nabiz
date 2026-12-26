using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class LagLogTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 20, 0, 0, TimeSpan.Zero);
    static readonly Diagnosis Good = new(Verdict.Good, "Bağlantı iyi", null, null);
    static readonly Diagnosis Bad = new(Verdict.BadLocal, "Sorun büyük ihtimalle Wi-Fi'da", null, null);
    static readonly Diagnosis Measuring = new(Verdict.Measuring, "Ölçülüyor…", null, null);
    readonly LagLog log = new();
    int t;

    void Feed(Diagnosis d, int seconds) { for (var i = 0; i < seconds; i++) log.Observe(T0.AddSeconds(t++), d); }

    [Fact]
    public void Iyiden_kotuye_tek_kayit()
    {
        Feed(Good, 5); Feed(Bad, 40);
        Assert.Equal(new LagEvent(T0.AddSeconds(5), Bad.Text), Assert.Single(log.Events));
    }

    [Theory]
    [InlineData(30, 1)] // ilk iyi ölçümden son iyi ölçüme 29 sn
    [InlineData(31, 2)] // 30 sn
    public void Yeni_kayit_icin_30_saniye_iyi_kalmali(int goodSamples, int events)
    {
        Feed(Good, 1); Feed(Bad, 3); Feed(Good, goodSamples); Feed(Bad, 1);
        Assert.Equal(events, log.Events.Count);
    }

    [Fact]
    public void Olcumden_dogrudan_kotuye_gecis_kayit_acmaz()
    {
        Feed(Measuring, 19); Feed(Bad, 5);
        Assert.Empty(log.Events);
    }

    [Fact]
    public void Yalnizca_son_50_kayit_yeniden_eskiye()
    {
        for (var i = 0; i < 51; i++) { Feed(Good, 31); Feed(Bad, 1); }
        Assert.Equal(50, log.Events.Count);
        Assert.True(log.Events[0].Time > log.Events[1].Time);
    }

    [Fact]
    public void Sifirlama_kayitlari_silmez_ama_yeniden_iyi_bekler()
    {
        Feed(Good, 1); Feed(Bad, 1); Feed(Good, 40);
        log.Reset();
        Feed(Bad, 5);
        Assert.Single(log.Events);
        Feed(Good, 31); Feed(Bad, 1);
        Assert.Equal(2, log.Events.Count);
    }
}
