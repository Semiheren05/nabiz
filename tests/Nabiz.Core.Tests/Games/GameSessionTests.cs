using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public class GameSessionTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 21, 0, 0, TimeSpan.FromHours(3));
    readonly GameSession s = new("Oyun", T0, 1000);
    double t = 1000, polled = 1000;
    bool front = true;

    /// <summary>Uygulamadaki gibi öndeki pencereye saniyede bir bakar.</summary>
    void Poll() { s.SetInFront(front, t); polled = t; }
    void One(double ms, string chain = "a")
    {
        s.AddFrame(new(1, chain, t, ms, ms * 0.95));
        t += ms;
        if (t - polled >= 1000) Poll();
    }
    void Run(double seconds, double ms = 10) { for (var end = t + seconds * 1000; t < end;) One(ms); }
    GameReport Report() { Poll(); return s.Report([]); }

    [Fact] public void Bitis_oyunun_onde_gorundugu_son_andir() { Run(60); var end = Report().End; front = false; t += 30_000; Assert.Equal(end, Report().End); Assert.InRange((end!.Value - T0).TotalSeconds, 59, 61); }
    static HardwareReading Hw(double gpu) => new(70, 30, gpu, 90, 4000, 8000, 10, 32);

    [Fact]
    public void Arkadaki_ve_ilk_5_saniyedeki_kareler_sayilmaz()
    {
        Run(60);
        front = false; Poll(); Run(30, 30); One(500);
        front = true; Poll(); One(400); Run(4); Run(11);
        var r = Report();
        Assert.InRange(r.PlayedSeconds, 64, 67); // 55 + ~10
        Assert.InRange(r.AverageFps!.Value, 99, 101);
        Assert.Equal(0, r.HitchCount + r.DropCount);
    }

    [Theory]
    [InlineData(100, 8)] // arkada 10 FPS'e düşen oyun
    [InlineData(700, 1)] // geçişte tek uzun kare
    public void Alt_tab_gec_fark_edilse_de_takilma_sayilmaz(double ms, int count)
    {
        Run(60); Poll();
        Run(0.1); // geçiş, bakıştan hemen sonra
        polled = double.PositiveInfinity;
        for (var i = 0; i < count; i++) One(ms);
        front = false; Poll();
        Run(10, 100);
        s.Finish(83);
        var r = s.Report([]);
        Assert.Equal(0, r.HitchCount + r.DropCount);
        Assert.InRange(r.AverageFps!.Value, 99.9, 100.1);
    }

    [Fact]
    public void Gec_gelen_kareler_kendi_zamanina_gore_sayilir()
    {
        Run(40); Poll();
        s.SetInFront(true, t + 2000); s.SetInFront(false, t + 3000); // kareler 2 sn geriden geliyor
        for (var i = 0; i < 300; i++) { s.AddFrame(new(1, "a", t, 10, 9)); t += 10; }
        s.SetInFront(false, t + 3000);
        Assert.InRange(s.Report([]).PlayedSeconds, 36.5, 37.5);
    }

    [Fact]
    public void Uyku_sureye_ve_olaylara_girmez()
    {
        Run(60); One(3_600_000); Run(60);
        var r = Report();
        Assert.InRange(r.PlayedSeconds, 110, 121);
        Assert.Equal(0, r.HitchCount + r.DropCount);
    }

    [Fact]
    public void Olay_sayisi_tam_ayrinti_en_cok_50()
    {
        Run(40);
        for (var i = 0; i < 60; i++) { One(100); Run(6); }
        Poll(); s.Finish(83);
        var r = s.Report([]);
        Assert.Equal(60, r.HitchCount);
        Assert.Equal(50, r.Hitches.Count);
    }

    [Fact]
    public void Olayin_saati_ve_nedeni()
    {
        Run(60);
        s.AddSystem(new(t, Hw(71) with { GpuMemUsedMb = 7900 }, null, null));
        One(100); Run(7);
        s.AddSystem(new(t, Hw(68), null, null));
        Poll(); s.Finish(83);
        var r = s.Report([]);
        var e = Assert.Single(r.Hitches);
        Assert.Equal("Ekran kartı belleği dolmuştu", e.Text);
        Assert.InRange((e.Time - T0).TotalSeconds, 59, 61);
        Assert.Equal(71, r.MaxGpuTemp);
        Assert.Equal(70, r.MaxCpuTemp);
    }

    [Fact]
    public void Fps_dususu_takilmadan_ayri_yazilir()
    {
        Run(70); Run(6, 25); Run(10);
        Poll(); s.Finish(83);
        var r = s.Report([]);
        Assert.Equal((0, 1), (r.HitchCount, r.DropCount));
        Assert.Equal("FPS düştü: Ekran kartı yetişemedi", Assert.Single(r.Hitches).Text);
    }

    [Fact]
    public void Yalniz_oyun_sirasindaki_lag_girer()
    {
        var r = s.Report([new LagEvent(T0.AddMinutes(5), "yeni"), new LagEvent(T0.AddMinutes(-1), "eski")]);
        Assert.Equal("yeni", Assert.Single(r.NetworkEvents).Text);
    }

    [Fact]
    public void Ikinci_goruntu_zinciri_ortalamayi_bozmaz()
    {
        for (var i = 0; i < 2000; i++) { One(10); s.AddFrame(new(1, "yan", t, 30, 1)); }
        Assert.InRange(Report().AverageFps!.Value, 99, 101);
        Assert.InRange(s.Fps(t)!.Value, 99, 101);
    }
}
