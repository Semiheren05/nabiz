using System.Text.Json;

namespace Nabiz.Core;

public sealed class SettingsStore(string path)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public AppSettings Load()
    {
        if (!File.Exists(path)) return new();
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json);
            if (settings is not null) return settings.Normalize();
        }
        catch (JsonException) { }

        File.Copy(path, Path.ChangeExtension(path, ".bozuk.json"), overwrite: true);
        return new();
    }

    /// <summary>Yarım dosya kalmasın diye önce geçici dosyaya yazar.</summary>
    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Json));
        File.Move(temp, path, overwrite: true);
    }
}
