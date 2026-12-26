using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public class GameDetectorTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 20, 0, 0, TimeSpan.Zero);
    static readonly ForegroundApp Game = new(10, "Oyun", "Güzel Oyun", "Oyun penceresi", true);
    readonly GameDetector d = new();
    string[] games = [], not = [];

    void At(double second, ForegroundApp? app) => d.Observe(T0.AddSeconds(second), app, games, not);
    void Play() { At(0, Game); At(5, Game); d.FramesSeen(10, 30); }

    [Fact]
    public void Bes_saniye_onde_kalan_aday_olur()
    {
        At(0, Game); At(4, Game);
        Assert.Equal(GameState.None, d.State);
        At(5, Game);
        Assert.Equal(GameState.Candidate, d.State);
        d.FramesSeen(10, 29);
        Assert.Equal(GameState.Candidate, d.State);
        d.FramesSeen(10, 1);
        Assert.Equal(GameState.Playing, d.State);
        Assert.True(d.InFront);
    }

    [Fact]
    public void Araya_pencere_girerse_sure_bastan_baslar()
    {
        At(0, Game); At(4, Game); At(4.5, null); At(5, Game); At(9, Game);
        Assert.Equal(GameState.None, d.State);
        At(10, Game);
        Assert.Equal(GameState.Candidate, d.State);
    }

    [Fact]
    public void Kare_uretmeyen_aday_duser_ve_30_saniye_denenmez()
    {
        At(0, Game); At(5, Game); At(15, Game);
        Assert.Equal(GameState.None, d.State);
        At(44, Game);
        Assert.Equal(GameState.None, d.State);
        At(45, Game);
        Assert.Equal(GameState.Candidate, d.State);
    }

    [Fact]
    public void Aday_arkaya_gecince_birakilir()
    {
        At(0, Game); At(5, Game); At(6, null);
        Assert.Equal(GameState.None, d.State);
    }

    [Theory]
    [InlineData("chrome")] [InlineData("MSEDGE")] [InlineData("vlc")] [InlineData("explorer")] [InlineData("Nabiz.App")]
    public void Haric_programlar_aday_olmaz(string exe)
    {
        var app = Game with { ExeName = exe };
        At(0, app); At(20, app);
        Assert.Equal(GameState.None, d.State);
    }

    [Fact]
    public void Listeler_kurali_degistirir()
    {
        var windowed = Game with { CoversScreen = false };
        At(0, windowed); At(5, windowed);
        Assert.Equal(GameState.None, d.State);
        games = ["oyun"];
        At(6, windowed); At(11, windowed);
        Assert.Equal(GameState.Candidate, d.State);
        not = ["OYUN"];
        At(12, windowed);
        Assert.Equal(GameState.None, d.State);
    }

    [Fact]
    public void Alt_tab_oyunu_bitirmez()
    {
        Play();
        var other = new ForegroundApp(11, "Baska", null, "x", true);
        At(6, other); At(30, other);
        Assert.Equal(GameState.Playing, d.State);
        Assert.False(d.InFront);
        Assert.Equal(10, d.Game!.ProcessId);
        At(31, Game);
        Assert.True(d.InFront);
        d.Exited(11);
        Assert.Equal(GameState.Playing, d.State);
        d.Exited(10);
        Assert.Equal(GameState.None, d.State);
        Assert.Null(d.Game);
    }

    [Fact]
    public void Oynarken_oyun_degil_denirse_birakir()
    {
        Play();
        not = ["Oyun"];
        At(6, Game);
        Assert.Equal(GameState.None, d.State);
    }

    [Theory]
    [InlineData("Minecraft 1.21.4", false, true)]
    [InlineData("Başka Java programı", false, false)]
    [InlineData("", true, false)]
    public void Java_programi(string title, bool covers, bool candidate)
    {
        games = ["javaw"];
        var app = new ForegroundApp(5, "javaw", "OpenJDK Platform binary", title, covers);
        At(0, app); At(5, app);
        Assert.Equal(candidate, d.State == GameState.Candidate);
    }

    [Theory]
    [InlineData("javaw", "OpenJDK Platform binary", "Minecraft 1.21.4", "Minecraft")]
    [InlineData("javaw", "OpenJDK Platform binary", "Minecraft* 1.21.4 - Singleplayer", "Minecraft")]
    [InlineData("java", "OpenJDK Platform binary", "Başka Oyun", "Başka Oyun")]
    [InlineData("poe", "Path of Exile 2", "x", "Path of Exile 2")]
    [InlineData("poe", " ", "Path of Exile 2", "Path of Exile 2")]
    [InlineData("poe", null, "", "poe")]
    public void Gorunen_ad(string exe, string? description, string title, string expected)
        => Assert.Equal(expected, GameDetector.DisplayName(new(1, exe, description, title, true)));
}
