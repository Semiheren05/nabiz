using Nabiz.Core.Games;
namespace Nabiz.Core.Tests.Games;

public sealed class ReportTests : IDisposable
{
    static readonly DateTimeOffset T0 = new(2026, 12, 26, 21, 0, 0, TimeSpan.FromHours(3));
    readonly string dir = Directory.CreateTempSubdirectory("nabiz").FullName;
    string Folder => Path.Combine(dir, "oyunlar");
    public void Dispose() => Directory.Delete(dir, true);

    static GameReport R(int day, double? fps = 100, double? gpu = 70, string game = "Oyun")
        => new(GameReport.NewId(T0.AddDays(day)), game, T0.AddDays(day), 600, fps, 80, gpu, null, 1,
            [new(T0.AddDays(day), "Neden belli değil")], []);

    [Fact]
    public void Karsilastirma()
    {
        var r = R(10, 104, 72);
        Assert.Null(r.CompareWith([r, R(1, game: "Başka"), R(11)]));
        Assert.Equal("Son oyununa göre: FPS +4, GPU 2° daha sıcak", r.CompareWith([R(1)]));
        Assert.Equal("Son 5 oyununa göre: FPS +4, GPU 2° daha sıcak",
            r.CompareWith([R(1, 1, 1), .. Enumerable.Range(2, 5).Select(i => R(i))]));
        Assert.Equal("Son oyununa göre: FPS −6, GPU 3° daha serin", r.CompareWith([R(1, 110, 75)]));
        Assert.Equal("Son oyununa göre: FPS aynı", r.CompareWith([R(1, 104.2, null)]));
        Assert.Null(r.CompareWith([R(1, null, null)]));
    }

    [Fact]
    public void Kaydet_yukle_sil()
    {
        var store = new ReportStore(Folder);
        Assert.Empty(store.LoadAll());
        store.Save(R(1)); store.Save(R(2)); store.Save(R(1, 90));
        var all = store.LoadAll();
        Assert.Equal([R(2).Id, R(1).Id], all.Select(r => r.Id));
        Assert.Equal(90, all[1].AverageFps);
        Assert.Equal("Neden belli değil", all[1].Hitches[0].Text);
        store.Delete(R(1).Id);
        Assert.Single(store.LoadAll());
    }

    [Fact]
    public void Bozuk_dosya_atlanir_ama_silinmez()
    {
        var store = new ReportStore(Folder);
        store.Save(R(1));
        var bad = Path.Combine(Folder, "20200101-000000.json");
        File.WriteAllText(bad, "{ bozuk");
        File.WriteAllText(Path.Combine(Folder, "20200101-000001.json"), "{}");
        Assert.Single(store.LoadAll());
        Assert.True(File.Exists(bad));
    }

    [Fact]
    public void En_cok_200_rapor()
    {
        var store = new ReportStore(Folder);
        for (var i = 0; i < 201; i++) store.Save(R(i));
        var all = store.LoadAll();
        Assert.Equal(200, all.Count);
        Assert.Equal(R(1).Id, all[^1].Id);
    }

    [Theory]
    [InlineData("..\\ayarlar")] [InlineData("../ayarlar")] [InlineData("")] [InlineData("C:\\x")]
    public void Klasor_disina_cikan_kimlik_reddedilir(string id)
    {
        var outside = Path.Combine(dir, "ayarlar.json");
        File.WriteAllText(outside, "{}");
        Assert.Throws<ArgumentException>(() => new ReportStore(Folder).Delete(id));
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public void Dusus_sayisi_olmayan_eski_rapor_acilir()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "20261226-210000.json"),
            """{"Id":"20261226-210000","Game":"Oyun","Start":"2026-12-26T21:00:00+03:00","PlayedSeconds":300,"HitchCount":2,"Hitches":[],"NetworkEvents":[]}""");
        var r = Assert.Single(new ReportStore(Folder).LoadAll());
        Assert.Equal((2, 0), (r.HitchCount, r.DropCount));
    }
}
