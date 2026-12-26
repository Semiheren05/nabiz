using System.Text.Json;
namespace Nabiz.Core.Tests.Games;

public class GameSettingsTests
{
    [Fact]
    public void Eski_ayar_dosyasi_ayni_kalir()
    {
        var s = JsonSerializer.Deserialize<AppSettings>("""{"OverlayItems":["gpu","ping"]}""")!.Normalize();
        Assert.Equal(["gpu", "ping"], s.OverlayItems);
        Assert.False(s.FpsEnabled);
        Assert.True(s.BottleneckLine);
        Assert.True(s.GameNotifications);
        Assert.Empty(s.Games);
        Assert.Empty(s.NotGames);
    }

    [Fact]
    public void Listeler_duzeltilir()
    {
        var s = JsonSerializer.Deserialize<AppSettings>("""{"OverlayItems":["fps"],"Games":["a","A",""," ",null],"NotGames":null}""")!.Normalize();
        Assert.Equal(["fps"], s.OverlayItems);
        Assert.Equal(["a"], s.Games);
        Assert.Empty(s.NotGames);
    }

    [Fact]
    public void Oyun_isaretleme_iki_listede_birden_kalmaz()
    {
        var s = new AppSettings { NotGames = ["x"] }.MarkGame("X", true);
        Assert.Equal(["X"], s.Games);
        Assert.Empty(s.NotGames);
        s = s.MarkGame("x", false);
        Assert.Empty(s.Games);
        Assert.Equal(["x"], s.NotGames);
    }
}
