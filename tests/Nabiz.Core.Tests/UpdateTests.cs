using System.Net;
using System.Text.Json;
namespace Nabiz.Core.Tests;

public class UpdateTests
{
    static readonly DateTimeOffset T0 = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    static readonly Version V1 = new(1, 0, 0);

    [Theory]
    [InlineData("v1.0.0", "1.0.0")] [InlineData("1.0.0", "1.0.0")] [InlineData("v1.10.0", "1.10.0")]
    [InlineData("v1.1.0-beta", null)] [InlineData("abc", null)] [InlineData("v1", null)] [InlineData("", null)] [InlineData(null, null)]
    [InlineData("v1.0.99999999999", null)] [InlineData("v1.0.0\n", null)]
    public void Etiket_okunur(string? tag, string? expected) => Assert.Equal(expected, ReleaseVersion.Parse(tag)?.ToString());

    [Fact]
    public void On_dokuzdan_buyuktur() => Assert.True(ReleaseVersion.Parse("v1.10.0") > ReleaseVersion.Parse("v1.9.0"));

    [Fact]
    public void Gunde_bir_bakilir()
    {
        Assert.True(UpdatePolicy.ShouldCheck(T0, new()));
        var s = new AppSettings { LastUpdateCheck = T0 };
        Assert.False(UpdatePolicy.ShouldCheck(T0.AddHours(24).AddMinutes(-1), s));
        Assert.True(UpdatePolicy.ShouldCheck(T0.AddHours(24), s));
        Assert.True(UpdatePolicy.ShouldCheck(T0.AddHours(-2), s)); // saat geri alınmış
        Assert.False(UpdatePolicy.ShouldCheck(T0.AddDays(9), s with { UpdateCheck = false }));
    }

    [Theory]
    [InlineData("1.1.0", "1.1.0")] [InlineData("1.0.0", null)] [InlineData("0.9.0", null)] [InlineData("bozuk", null)] [InlineData(null, null)]
    public void Yalniz_daha_yeni_surum(string? latest, string? expected)
        => Assert.Equal(expected, UpdatePolicy.Available(V1, new() { LatestVersion = latest }));

    [Fact]
    public void Ayni_surum_bir_kez_bildirilir()
    {
        var s = new AppSettings { LatestVersion = "1.1.0" };
        Assert.True(UpdatePolicy.ShouldNotify(V1, s, false));
        Assert.False(UpdatePolicy.ShouldNotify(V1, s, true));
        Assert.False(UpdatePolicy.ShouldNotify(V1, s with { UpdateCheck = false }, false));
        s = s with { NotifiedVersion = "1.1.0" };
        Assert.False(UpdatePolicy.ShouldNotify(V1, s, false));
        Assert.True(UpdatePolicy.ShouldNotify(V1, s with { LatestVersion = "1.2.0" }, false));
        Assert.False(UpdatePolicy.ShouldNotify(new(1, 1, 0), s with { NotifiedVersion = null }, false));
    }

    [Fact]
    public void Eski_ayar_dosyasinda_denetim_acik()
        => Assert.True(JsonSerializer.Deserialize<AppSettings>("""{"Hotkey":"Ctrl+Shift+M"}""")!.Normalize().UpdateCheck);

    sealed class Fake(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) { Request = r; return Task.FromResult(reply()); }
    }

    static Task<ReleaseCheck> Check(HttpStatusCode code, string body) => ReleaseClient.LatestAsync(
        new HttpClient(new Fake(() => new(code) { Content = new StringContent(body) })), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Yanitlar()
    {
        Assert.Equal(new(true, "1.1.0"), await Check(HttpStatusCode.OK, """{"tag_name":"v1.1.0","html_url":"http://kotu.example"}"""));
        Assert.Equal(new(true, null), await Check(HttpStatusCode.OK, """{"tag_name":"v1.1.0-beta"}"""));
        Assert.Equal(new(true, null), await Check(HttpStatusCode.OK, "{ bozuk"));
        Assert.Equal(new(true, null), await Check(HttpStatusCode.OK, "[1]"));
        Assert.Equal(new(true, null), await Check(HttpStatusCode.OK, """{"tag_name":5}"""));
        Assert.Equal(new(true, null), await Check(HttpStatusCode.NotFound, ""));
        Assert.Equal(new(true, null), await Check(HttpStatusCode.Forbidden, ""));
        Assert.Equal(new(false, null), await Check(HttpStatusCode.BadGateway, ""));
    }

    [Fact]
    public async Task Ag_hatasi_ve_zaman_asimi_denetim_sayilmaz()
    {
        Assert.Equal(new(false, null), await ReleaseClient.LatestAsync(new(new Fake(() => throw new HttpRequestException())), TestContext.Current.CancellationToken));
        Assert.Equal(new(false, null), await ReleaseClient.LatestAsync(new(new Fake(() => throw new TaskCanceledException())), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Istek_kimlik_tasimaz()
    {
        var fake = new Fake(() => new(HttpStatusCode.NotFound));
        await ReleaseClient.LatestAsync(ReleaseClient.CreateHttp(V1, fake), TestContext.Current.CancellationToken);
        Assert.Equal("https://api.github.com/repos/Semiheren05/nabiz/releases/latest", fake.Request!.RequestUri!.ToString());
        Assert.Equal("Nabiz/1.0.0", fake.Request.Headers.UserAgent.ToString());
        Assert.Equal(["User-Agent"], fake.Request.Headers.Select(h => h.Key));
    }
}
