using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class HistoryTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 20, 0, 0, TimeSpan.Zero);
    static PingSample S(double sec) => new(T0.AddSeconds(sec), true, true, 3, 15, 16, 0, 0);

    [Fact]
    public void Kapasite_dolunca_ilk_deger_atilir()
    {
        var h = new History(300);
        for (var i = 0; i <= 300; i++) h.Add(i);
        Assert.Equal(300, h.Values.Count);
        Assert.Equal(1, h.Values[0]);
        Assert.Equal(300, h.Values[^1]);
    }

    [Fact]
    public void Bos_deger_korunur()
    {
        var h = new History(3);
        h.Add(1); h.Add(null);
        Assert.Equal([1, null], h.Values);
    }

    [Fact]
    public void Pencere_en_fazla_60_olcum_tutar()
    {
        var w = new PingWindow();
        for (var i = 0; i < 70; i++) w.Add(S(i), "a");
        Assert.Equal(60, w.Samples.Count);
        Assert.Equal(T0.AddSeconds(69), w.Samples[^1].Time);
    }

    [Fact]
    public void Uyku_arasi_pencereyi_temizler()
    {
        var w = new PingWindow();
        w.Add(S(0), "a"); w.Add(S(5), "a");
        Assert.Equal(2, w.Samples.Count);
        w.Add(S(10.5), "a");
        Assert.Single(w.Samples);
    }

    [Fact]
    public void Ag_degisimi_pencereyi_temizler()
    {
        var w = new PingWindow();
        w.Add(S(0), "wifi"); w.Add(S(1), "kablo");
        Assert.Single(w.Samples);
    }
}
