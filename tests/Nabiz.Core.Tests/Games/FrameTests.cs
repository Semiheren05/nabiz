using System.Globalization;
using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public class FrameTests
{
    const string Header = "Application,ProcessID,SwapChainAddress,CPUStartQPCTimeInMs,MsBetweenPresents,MsGPUBusy";

    [Fact]
    public void Sutunlari_adiyla_ve_noktali_sayiyla_okur()
    {
        CultureInfo.CurrentCulture = new("tr-TR");
        var csv = new FrameCsv();
        Assert.Null(csv.Parse("\uFEFFMsGPUBusy,MsBetweenPresents,CPUStartQPCTimeInMs,SwapChainAddress,ProcessID"));
        Assert.True(csv.HeaderValid);
        Assert.Equal(new Frame(42, "0xA", 1000.5, 16.67, 9.5), csv.Parse("9.5,16.67,1000.5,0xA,42"));
    }

    [Fact]
    public void Eksik_deger_null_olur()
    {
        var csv = new FrameCsv();
        csv.Parse(Header);
        Assert.Null(csv.Parse("a.exe,1,0xA,10,5,NA")!.Value.GpuBusyMs);
        Assert.Null(csv.Parse("a.exe,1,0xA,10,NA,3"));
        Assert.Null(csv.Parse("a.exe,1"));
        Assert.Null(csv.Parse(""));
    }

    [Fact]
    public void Zorunlu_sutun_yoksa_baslik_gecersiz()
    {
        var csv = new FrameCsv();
        csv.Parse("Application,ProcessID,SwapChainAddress,CPUStartQPCTimeInMs");
        Assert.False(csv.HeaderValid);
        Assert.Null(csv.Parse("a.exe,1,0xA,10"));
    }

    [Fact]
    public void Gercek_cikti_okunur()
    {
        var csv = new FrameCsv();
        var frames = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Games", "ornek.csv")).Select(csv.Parse).OfType<Frame>().ToList();
        Assert.Equal(499, frames.Count);
        Assert.All(frames, f => Assert.InRange(f.FrameMs, 1, 50));
        Assert.All(frames, f => Assert.NotNull(f.GpuBusyMs));
    }
}
