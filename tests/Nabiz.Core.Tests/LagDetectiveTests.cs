using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class LagDetectiveTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 20, 0, 0, TimeSpan.Zero);

    static List<PingSample> Window(int count, double? gw, double? a, double? b, double down = 0,
        bool connected = true, bool wireless = true, double up = 0)
        => Enumerable.Range(0, count)
            .Select(i => new PingSample(T0.AddSeconds(i), connected, wireless, gw, a, b, down, up)).ToList();

    static Diagnosis Eval(List<PingSample> w, double? down = null, double? up = null)
        => LagDetective.Evaluate(w, 80, down, up);

    static void Check(Diagnosis d, Verdict v, string text)
    {
        Assert.Equal(v, d.Verdict);
        Assert.Equal(text, d.Text);
    }

    [Fact] public void Bagdastirici_yok() => Check(Eval(Window(5, null, null, null, connected: false)), Verdict.NoNetwork, "Ağ bağlantısı yok");
    [Fact] public void Bos_pencere() => Assert.Equal(Verdict.Measuring, Eval([]).Verdict);
    [Fact] public void Az_olcum() => Check(Eval(Window(19, 3, 15, 16)), Verdict.Measuring, "Ölçülüyor…");
    [Fact] public void Yirmi_olcum_yeter() => Assert.Equal(Verdict.Good, Eval(Window(20, 3, 15, 16)).Verdict);
    [Fact] public void Modem_sessiz_internet_iyi() => Assert.Equal(Verdict.Good, Eval(Window(60, null, 15, 16)).Verdict);
    [Fact] public void Modem_sessiz_internet_kotu() => Check(Eval(Window(60, null, 120, 130)), Verdict.BadUnknownSource, "Bağlantı kötü, kaynağı ayırt edilemiyor");
    [Fact] public void Her_sey_iyi() => Check(Eval(Window(60, 3, 15, 16)), Verdict.Good, "Bağlantı iyi");
    [Fact] public void Tek_adres_kotu() => Assert.Equal(Verdict.Good, Eval(Window(60, 3, 300, 16)).Verdict);
    [Fact] public void Trafik_yogun() => Check(Eval(Window(60, 3, 120, 130, down: 71), 100, 20), Verdict.BadTrafficHeavy, "Bir indirme ya da yükleme hattı dolduruyor olabilir");
    [Fact] public void Yukleme_yogun() => Assert.Equal(Verdict.BadTrafficHeavy, Eval(Window(60, 3, 120, 130, up: 15), 100, 20).Verdict);
    [Fact] public void Hiz_testi_yok() => Assert.Equal(Verdict.BadProvider, Eval(Window(60, 3, 120, 130, down: 71)).Verdict);
    [Fact] public void Modem_kotu_wifi() => Check(Eval(Window(60, 25, 120, 130)), Verdict.BadLocal, "Sorun büyük ihtimalle Wi-Fi'da");
    [Fact] public void Modem_kotu_kablo() => Check(Eval(Window(60, 25, 120, 130, wireless: false)), Verdict.BadLocal, "Sorun büyük ihtimalle ev ağında");
    [Fact] public void Modem_iyi() => Check(Eval(Window(60, 3, 120, 130)), Verdict.BadProvider, "Sorun büyük ihtimalle sağlayıcıda ya da internet tarafında");
    [Fact] public void Tam_sinir_iyidir() => Assert.Equal(Verdict.Good, Eval(Window(60, 3, 80, 80)).Verdict);

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Kayip_siniri(int lost, bool bad)
    {
        var w = Window(60, 3, 15, 16);
        for (var i = 0; i < lost; i++) w[i * 5] = w[i * 5] with { InternetAMs = null, InternetBMs = null };
        Assert.Equal(bad, Eval(w).IsBad);
    }

    [Fact]
    public void Dalgalanma_tek_basina_kotudur()
    {
        var w = Window(60, 3, 15, 15);
        for (var i = 0; i < 60; i += 2) w[i] = w[i] with { InternetAMs = 45, InternetBMs = 45 };
        Assert.True(Eval(w).IsBad);
    }

    [Fact]
    public void Yalnizca_son_60_olcum_sayilir()
        => Assert.Equal(Verdict.Good, Eval([.. Window(60, 3, 300, 300), .. Window(60, 3, 15, 16)]).Verdict);

    [Fact]
    public void Olcum_yok_ve_sayiliyor_kotu_sayilmaz()
    {
        Assert.False(Eval(Window(5, 3, 300, 300)).IsBad);
        Assert.False(Eval(Window(60, null, null, null, connected: false)).IsBad);
    }

    [Fact]
    public void Yavas_ama_kayipsiz_adres_iyi_adresi_golgelemez()
    {
        var w = Window(60, 3, 300, 15);
        w[10] = w[10] with { InternetBMs = null };
        Assert.Equal(Verdict.Good, Eval(w).Verdict);
    }

    [Fact]
    public void Dalgali_adres_iyi_adresi_golgelemez()
    {
        var w = Window(60, 3, 14, 15);
        for (var i = 0; i < 60; i += 3) w[i] = w[i] with { InternetAMs = 70 };
        Assert.Equal(Verdict.Good, Eval(w).Verdict);
    }

    [Theory]
    [InlineData(20, Verdict.BadProvider)]
    [InlineData(21, Verdict.BadLocal)]
    public void Modem_gecikme_siniri(double gw, Verdict v) => Assert.Equal(v, Eval(Window(60, gw, 120, 130)).Verdict);

    [Fact]
    public void Modem_kaybi_tek_basina_kotudur()
    {
        var w = Window(60, 3, 120, 130);
        for (var i = 0; i < 3; i++) w[i * 5] = w[i * 5] with { GatewayMs = null };
        Assert.Equal(Verdict.BadLocal, Eval(w).Verdict);
    }
}
