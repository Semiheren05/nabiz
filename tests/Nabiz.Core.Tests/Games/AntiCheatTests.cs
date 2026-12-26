using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public class AntiCheatTests
{
    [Theory]
    [InlineData("cs2")] [InlineData("CS2")] [InlineData("VALORANT-Win64-Shipping")] [InlineData("FiveM")] [InlineData("FiveM_b3258_GTAProcess")]
    public void Korumali_oyun_acikken_olcum_durur(string exe)
    {
        Assert.Equal(exe, AntiCheat.Blocker(["explorer", exe], []));
        Assert.Null(AntiCheat.Blocker(["explorer", exe], [exe.ToLowerInvariant()]));
    }

    [Theory]
    [InlineData("FACEIT")] [InlineData("faceitclient")] [InlineData("vgc")]
    public void Koruma_programi_izinle_gecilmez(string exe)
    {
        Assert.Equal(exe, AntiCheat.Blocker([exe], ["cs2", exe]));
        Assert.Equal(exe, AntiCheat.Blocker(["cs2", exe], ["cs2"]));
        Assert.True(AntiCheat.IsGuard(exe));
    }

    [Fact]
    public void Digerleri_engellemez()
        => Assert.Null(AntiCheat.Blocker(["PathOfExileSteam", "javaw", "chrome", "Nabiz.App"], []));

    [Fact]
    public void Korumali_oyun_izinsiz_aday_olmaz()
    {
        var app = new ForegroundApp(5, "cs2", null, "Counter-Strike 2", true);
        var t = DateTimeOffset.UnixEpoch;
        var d = new GameDetector();
        d.Observe(t, app, [], []); d.Observe(t.AddSeconds(9), app, [], []);
        Assert.Equal(GameState.None, d.State);
        d.Observe(t.AddSeconds(10), app, ["cs2"], []); d.Observe(t.AddSeconds(15), app, ["cs2"], []);
        Assert.Equal(GameState.Candidate, d.State);
    }
}
