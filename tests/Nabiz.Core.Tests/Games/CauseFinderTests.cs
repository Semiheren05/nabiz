using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public class CauseFinderTests
{
    static readonly HardwareReading Calm = new(60, 30, 60, 90, 4000, 8000, 10, 32);
    static Hitch H(double? gpu = 0.6) => new(HitchKind.Stutter, 10000, 10100, 100, gpu);
    static string Find(HardwareReading? h, double? gpu = 0.6, double at = 10000, string? other = null, double? cpu = null)
        => CauseFinder.Find(H(gpu), [new SystemSample(at, h, other, cpu)], 83);

    [Fact] public void Ekran_karti_bellegi() => Assert.Equal("Ekran kartı belleği dolmuştu", Find(Calm with { GpuMemUsedMb = 7600 }));
    [Fact] public void Ram() => Assert.Equal("RAM dolmuştu", Find(Calm with { RamUsedGb = 30.4 }));
    [Fact] public void Baska_program() => Assert.Equal("chrome işlemciyi yoruyordu", Find(Calm, other: "chrome", cpu: 25));
    [Fact] public void Sicaklik() => Assert.Equal("Ekran kartı çok sıcaktı, yavaşlamış olabilir", Find(Calm with { GpuTemp = 83 }));
    [Fact] public void Ekran_karti_yetisemedi() => Assert.Equal("Ekran kartı yetişemedi", Find(Calm, 0.8));
    [Fact] public void Islemci_bekletti() => Assert.Equal("İşlemci ya da oyunun kendisi bekletti", Find(Calm, 0.49));

    [Fact]
    public void Sinirin_altinda_neden_belli_degil()
    {
        var h = Calm with { GpuMemUsedMb = 7599, RamUsedGb = 30.3, GpuTemp = 82.9 };
        Assert.Equal("Neden belli değil", Find(h, 0.5, other: "chrome", cpu: 24.9));
        Assert.Equal("Neden belli değil", Find(null, null));
        Assert.Equal("Neden belli değil", CauseFinder.Find(H(null), [], 83));
    }

    [Fact]
    public void Ustteki_neden_kazanir()
        => Assert.Equal("Ekran kartı belleği dolmuştu", Find(Calm with { GpuMemUsedMb = 8000, RamUsedGb = 32, GpuTemp = 90 }, 0.9, other: "x", cpu: 90));

    [Theory]
    [InlineData(4999, false)] [InlineData(5000, true)] [InlineData(11100, true)] [InlineData(11101, false)]
    public void Yalniz_yakin_olcumler(double at, bool used)
        => Assert.Equal(used, Find(Calm with { GpuMemUsedMb = 8000 }, at: at) == "Ekran kartı belleği dolmuştu");

    static BottleneckMeter Meter(double? gpuMs)
    {
        var m = new BottleneckMeter();
        for (var t = 0.0; t <= 11000; t += 10) m.Add(new(1, "a", t, 10, gpuMs));
        return m;
    }

    [Theory]
    [InlineData(9.0, "Seni ekran kartı sınırlıyor")]
    [InlineData(6.9, "Ekran kartında boşluk var: işlemci ya da FPS sınırı")]
    [InlineData(8.0, null)]
    [InlineData(null, null)]
    public void Darbogaz(double? gpuMs, string? expected) => Assert.Equal(expected, Meter(gpuMs).Text(11000));

    [Fact]
    public void Darbogaz_10_saniyede_bir_degisir()
    {
        var m = Meter(9.5);
        Assert.Equal("Seni ekran kartı sınırlıyor", m.Text(11000));
        for (var t = 11010.0; t <= 20990; t += 10) m.Add(new(1, "a", t, 10, 3));
        Assert.Equal("Seni ekran kartı sınırlıyor", m.Text(20990));
        m.Add(new(1, "a", 21000, 10, 3));
        Assert.StartsWith("Ekran kartında boşluk", m.Text(21000));
    }

    [Fact]
    public void Yeterli_veri_yoksa_yorum_yok()
    {
        var m = new BottleneckMeter();
        for (var t = 0.0; t < 5000; t += 10) m.Add(new(1, "a", t, 10, 9.5));
        Assert.Null(m.Text(5000));
    }

    [Fact]
    public void Kare_gelmeyince_darbogaz_yorumu_kalkar()
    {
        var m = Meter(9.5);
        Assert.NotNull(m.Text(11000));
        Assert.NotNull(m.Text(16000));
        Assert.Null(m.Text(17100));
    }
}
