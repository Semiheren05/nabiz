using System.Globalization;
using Nabiz.Core;
namespace Nabiz.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("nabiz").FullName;
    string File_ => Path.Combine(dir, "alt", "ayarlar.json");
    public void Dispose() => Directory.Delete(dir, true);

    void Write(string json) { Directory.CreateDirectory(Path.GetDirectoryName(File_)!); File.WriteAllText(File_, json); }

    [Fact]
    public void Kaydet_ve_yukle_turkce_kulturde()
    {
        CultureInfo.CurrentCulture = new("tr-TR");
        var store = new SettingsStore(File_);
        store.Save(new AppSettings { OverlayOpacity = 0.65, Ping = new(40.5, 90), OverlayX = -1200, OverlayItems = ["gpu", "net"] });
        var s = store.Load();
        Assert.Equal(0.65, s.OverlayOpacity);
        Assert.Equal(new Threshold(40.5, 90), s.Ping);
        Assert.Equal(-1200, s.OverlayX);
        Assert.Equal(["gpu", "net"], s.OverlayItems);
        Assert.Contains("0.65", File.ReadAllText(File_));
    }

    [Fact]
    public void Dosya_yoksa_varsayilan()
    {
        var s = new SettingsStore(File_).Load();
        Assert.Equal(new Threshold(50, 80), s.Ping);
        Assert.Equal(new Threshold(80, 90), s.CpuTemp);
        Assert.Equal(new Threshold(75, 83), s.GpuTemp);
        Assert.Equal("Ctrl+Shift+M", s.Hotkey);
        Assert.False(s.StartWithWindows);
        Assert.False(s.CpuTempEnabled);
    }

    [Theory]
    [InlineData("{ bozuk")]
    [InlineData("")]
    [InlineData("null")]
    public void Bozuk_dosya_yedeklenir(string content)
    {
        Write(content);
        Assert.Equal(new Threshold(50, 80), new SettingsStore(File_).Load().Ping);
        Assert.Equal(content, File.ReadAllText(Path.ChangeExtension(File_, ".bozuk.json")));
    }

    [Fact]
    public void Gecersiz_alanlar_varsayilana_doner()
    {
        Write("""{"Ping":{"Yellow":90,"Red":80},"CpuTemp":null,"GpuTemp":{"Yellow":70,"Red":80},"OverlayOpacity":0,"OverlayItems":["ping","uydurma"],"Hotkey":null,"SpeedDownMbps":-5}""");
        var s = new SettingsStore(File_).Load();
        Assert.Equal(new Threshold(50, 80), s.Ping);
        Assert.Equal(new Threshold(80, 90), s.CpuTemp);
        Assert.Equal(new Threshold(70, 80), s.GpuTemp);
        Assert.Equal(0.85, s.OverlayOpacity);
        Assert.Equal(["ping"], s.OverlayItems);
        Assert.Equal("Ctrl+Shift+M", s.Hotkey);
        Assert.Null(s.SpeedDownMbps);
    }
}
