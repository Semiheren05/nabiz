using System.Text.Json;
namespace Nabiz.Core.Tests;

public class StatusTests
{
    static readonly AppSettings S = new();
    static readonly Diagnosis Good = new(Verdict.Good, "Bağlantı iyi", null, null);
    static readonly HardwareReading Calm = new(60, 30, 60, 40, 4000, 8000, 10, 32);
    static Status Of(Diagnosis? d = null, HardwareReading? h = null, LagEvent? lag = null) => Status.Of(d ?? Good, h ?? Calm, S, lag);

    [Fact] public void Her_sey_yolunda() => Assert.Equal(("Her şey yolunda", Level.Normal), (Of().Headline, Of().Level));
    [Fact] public void Olculuyor() => Assert.Equal("Hız testi sürüyor…", Of(new(Verdict.Measuring, "Hız testi sürüyor…", null, null)).Headline);

    [Fact]
    public void Baglanti_sorunu_metniyle_yazilir()
        => Assert.Equal(("Sorun büyük ihtimalle Wi-Fi'da", Level.Red), (Of(new(Verdict.BadLocal, "Sorun büyük ihtimalle Wi-Fi'da", null, null)).Headline,
            Of(new(Verdict.NoNetwork, "Ağ bağlantısı yok", null, null)).Level));

    [Fact]
    public void Sicaklik_her_seyden_once_gelir()
    {
        var bad = new Diagnosis(Verdict.BadLocal, "x", null, null);
        Assert.Equal(("Ekran kartı çok sıcak", Level.Red), (Of(bad, Calm with { GpuTemp = 83 }).Headline, Of(bad, Calm with { GpuTemp = 83 }).Level));
        Assert.Equal("İşlemci çok sıcak", Of(bad, Calm with { CpuTemp = 90 }).Headline);
    }

    [Fact]
    public void Dolu_bellek_uyarisi()
    {
        Assert.Equal(("Ekran kartı belleği dolmak üzere", Level.Yellow), (Of(h: Calm with { GpuMemUsedMb = 7600 }).Headline, Of(h: Calm with { GpuMemUsedMb = 7600 }).Level));
        Assert.Equal("RAM dolmak üzere", Of(h: Calm with { RamUsedGb = 30.4 }).Headline);
        Assert.Equal("Her şey yolunda", Of(h: Calm with { GpuMemUsedMb = 7500, RamUsedGb = 30 }).Headline);
    }

    [Fact]
    public void Donanim_okunamazsa_da_calisir() => Assert.Equal("Her şey yolunda", Status.Of(Good, null, S, null).Headline);

    [Fact]
    public void Ayrinti_son_lag()
    {
        Assert.Equal("Nabız açıldığından beri lag olmadı", Of().Detail);
        Assert.Equal("Son lag 21.14: Sorun büyük ihtimalle Wi-Fi'da", Of(lag: new(new(2026, 12, 26, 21, 14, 5, TimeSpan.FromHours(3)), "Sorun büyük ihtimalle Wi-Fi'da")).Detail);
    }

    [Theory]
    [InlineData(0.0, 0.0)] [InlineData(40.0, 0.4)] [InlineData(80.0, 0.8)] [InlineData(500.0, 1.0)] [InlineData(null, 0.0)]
    public void Gecikme_kadrani_kirmizi_siniri_yuzde_80de_gosterir(double? ms, double expected)
        => Assert.Equal(expected, Gauge.Ping(ms, new(50, 80)), 6);

    [Theory]
    [InlineData(66.0, 100.0, 0.66)] [InlineData(120.0, 100.0, 1.0)] [InlineData(-3.0, 100.0, 0.0)] [InlineData(5.0, 0.0, 0.0)] [InlineData(5.0, null, 0.0)]
    public void Oran(double value, double? max, double expected) => Assert.Equal(expected, Gauge.Fraction(value, max), 6);

    [Fact]
    public void Gosterge_bicimi()
    {
        Assert.Equal("halkali", new AppSettings().OverlayStyle);
        Assert.Equal("halkali", JsonSerializer.Deserialize<AppSettings>("""{"OverlayStyle":"bozuk"}""")!.Normalize().OverlayStyle);
        AppSettings Read(string json) => JsonSerializer.Deserialize<AppSettings>(json)!.Normalize();
        Assert.Equal(1, Read("{}").OverlayScale); // eski ayar dosyası
        Assert.Equal((0.5, 2, 1.35), (Read("""{"OverlayScale":0.1}""").OverlayScale, Read("""{"OverlayScale":9}""").OverlayScale, Read("""{"OverlayScale":1.35}""").OverlayScale));
        Assert.Equal("sade", JsonSerializer.Deserialize<AppSettings>("""{"OverlayStyle":"sade"}""")!.Normalize().OverlayStyle);
    }

    [Theory]
    [InlineData(1700, 16, 1620, 16)] [InlineData(1800, 16, 1920, 16)] [InlineData(100, 1060, 100, 1000)] [InlineData(-20, 50, 0, 50)] [InlineData(50, 50, 50, 50)] [InlineData(2000, 10, 2000, 10)]
    public void Buyuyen_gosterge_ekranda_kalir(double x, double y, double ex, double ey)
        => Assert.Equal((ex, ey), OverlayPlacement.KeepInside(x, y, 300, 80, [new(0, 0, 1920, 1080), new(1920, 0, 1920, 1080)]));
}
