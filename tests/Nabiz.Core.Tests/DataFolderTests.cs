using System.Diagnostics;
namespace Nabiz.Core.Tests;

public sealed class DataFolderTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("nabiz").FullName;
    string Data => Path.Combine(root, "Nabiz");
    public void Dispose() => Directory.Delete(root, true);

    string Put(params string[] parts)
    {
        var path = Path.Combine([root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
        return path;
    }
    static void Junction(string link, string target) => Process.Start(new ProcessStartInfo("cmd", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!.WaitForExit();

    [Fact]
    public void Bilinen_dosyalar_ve_bos_klasor_silinir()
    {
        Put("Nabiz", "ayarlar.json"); Put("Nabiz", "ayarlar.json.tmp"); Put("Nabiz", "ayarlar.bozuk.json"); Put("Nabiz", "gunluk.txt");
        Put("Nabiz", "oyunlar", "20261226-210000.json"); Put("Nabiz", "oyunlar", "20261226-210000.json.tmp");
        DataFolder.Delete(Data);
        Assert.False(Directory.Exists(Data));
        DataFolder.Delete(Data); // yokken hata vermez
    }

    [Fact]
    public void Bilinmeyen_dosya_kalir()
    {
        var mine = Put("Nabiz", "notlarim.txt"); var other = Put("Nabiz", "oyunlar", "liste.json"); var settings = Put("Nabiz", "ayarlar.json");
        DataFolder.Delete(Data);
        Assert.True(File.Exists(mine) && File.Exists(other));
        Assert.False(File.Exists(settings));
    }

    [Fact]
    public void Yonlendirilmis_klasorlere_dokunulmaz()
    {
        var outside = Put("disari", "20261226-210000.json");
        Put("Nabiz", "ayarlar.json");
        Junction(Path.Combine(Data, "oyunlar"), Path.Combine(root, "disari"));
        Assert.True(File.Exists(Path.Combine(Data, "oyunlar", "20261226-210000.json")));
        DataFolder.Delete(Data);
        Assert.True(File.Exists(outside));

        var settings = Put("disari2", "ayarlar.json");
        var link = Path.Combine(root, "Nabiz2");
        Junction(link, Path.Combine(root, "disari2"));
        DataFolder.Delete(link);
        Assert.True(File.Exists(settings));
        Directory.Delete(link);
        Directory.Delete(Path.Combine(Data, "oyunlar"));
    }
}
