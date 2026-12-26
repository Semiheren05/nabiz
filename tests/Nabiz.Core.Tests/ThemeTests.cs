using System.Globalization;
using System.Text.Json;
namespace Nabiz.Core.Tests;

public class ThemeTests
{
    static double[] Linear(string hex) => [.. Enumerable.Range(0, 3).Select(i => int.Parse(hex.AsSpan(1 + 2 * i, 2), NumberStyles.HexNumber) / 255.0)
        .Select(c => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4))];
    static double Luminance(string hex) => Linear(hex) is var c ? 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2] : 0;
    static double Contrast(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
    static double[] Lab(string hex)
    {
        var c = Linear(hex);
        static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : 7.787 * t + 16.0 / 116;
        var x = F((0.4124 * c[0] + 0.3576 * c[1] + 0.1805 * c[2]) / 0.95047);
        var y = F(0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]);
        var z = F((0.0193 * c[0] + 0.1192 * c[1] + 0.9505 * c[2]) / 1.08883);
        return [116 * y - 16, 500 * (x - y), 200 * (y - z)];
    }
    static double Distance(string a, string b) => Math.Sqrt(Lab(a).Zip(Lab(b), (p, q) => (p - q) * (p - q)).Sum());

    public static TheoryData<string> Keys => [.. Theme.All.Select(t => t.Key)];

    [Theory, MemberData(nameof(Keys))]
    public void Yazilar_okunur(string key)
    {
        var t = Theme.Of(key);
        foreach (var back in new[] { t.Back, t.Panel })
            foreach (var (name, color) in new[] { ("Ink", t.Ink), ("Muted", t.Muted), ("Net", t.Net), ("Gpu", t.Gpu), ("Cpu", t.Cpu), ("Warn", t.Warn), ("Bad", t.Bad) })
                Assert.True(Contrast(color, back) >= 4.5, $"{key} {name} {back}: {Contrast(color, back):0.00}");
    }

    /// <summary>Sakin bir halka uyarı gibi görünmemeli.</summary>
    [Theory, MemberData(nameof(Keys))]
    public void Olcum_renkleri_uyaridan_ayrilir(string key)
    {
        var t = Theme.Of(key);
        foreach (var (name, own) in new[] { ("Net", t.Net), ("Gpu", t.Gpu), ("Cpu", t.Cpu) })
            foreach (var alarm in new[] { t.Warn, t.Bad })
                Assert.True(Distance(own, alarm) >= 28, $"{key} {name} {alarm}: {Distance(own, alarm):0}");
        Assert.True(Distance(t.Net, t.Gpu) >= 25 && Distance(t.Gpu, t.Cpu) >= 25 && Distance(t.Net, t.Cpu) >= 25,
            $"{key}: {Distance(t.Net, t.Gpu):0} {Distance(t.Gpu, t.Cpu):0} {Distance(t.Net, t.Cpu):0}");
        Assert.True(Distance(t.Warn, t.Bad) >= 28);
    }

    [Fact]
    public void Tema_ve_bicim_ayarlari()
    {
        static AppSettings Read(string json) => JsonSerializer.Deserialize<AppSettings>(json)!.Normalize();
        Assert.Equal(("gece", "halkali"), (Read("{}").Theme, Read("{}").OverlayStyle));
        Assert.Equal("gece", Read("""{"Theme":"uydurma"}""").Theme);
        Assert.Equal("gece", Read("""{"Theme":null}""").Theme);
        Assert.Equal("gunduz", Read("""{"Theme":"gunduz"}""").Theme);
        foreach (var style in AppSettings.OverlayStyles) Assert.Equal(style, Read($$"""{"OverlayStyle":"{{style}}"}""").OverlayStyle);
        Assert.Equal(["halkali", "tek", "kart", "sade"], AppSettings.OverlayStyles);
    }
}
