using System.Text.Json;
using System.Text.RegularExpressions;

namespace Nabiz.Core.Games;

/// <summary>Her raporu ayrı bir JSON dosyasında tutar.</summary>
public sealed partial class ReportStore(string folder)
{
    const int MaxReports = 200;
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    [GeneratedRegex(@"^\d{8}-\d{6}\z")] private static partial Regex IdPattern { get; }

    string PathOf(string id) => IdPattern.IsMatch(id) ? Path.Combine(folder, id + ".json") : throw new ArgumentException("Geçersiz rapor kimliği", nameof(id));

    /// <summary>Yarım dosya kalmasın diye önce geçici dosyaya yazar.</summary>
    public void Save(GameReport report)
    {
        var path = PathOf(report.Id);
        Directory.CreateDirectory(folder);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(report, Json));
        File.Move(path + ".tmp", path, overwrite: true);
        foreach (var old in Files().Skip(MaxReports)) File.Delete(old);
    }

    /// <summary>Yeniden eskiye doğru. Okunamayan dosya atlanır, silinmez.</summary>
    public IReadOnlyList<GameReport> LoadAll()
    {
        var reports = new List<GameReport>();
        foreach (var file in Files())
        {
            try
            {
                if (JsonSerializer.Deserialize<GameReport>(File.ReadAllText(file), Json) is { Game: not null, Hitches: not null, NetworkEvents: not null } r
                    && r.Id == Path.GetFileNameWithoutExtension(file)) reports.Add(r);
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        }
        return reports;
    }

    public void Delete(string id) => File.Delete(PathOf(id));

    IEnumerable<string> Files() => !Directory.Exists(folder) ? []
        : Directory.GetFiles(folder, "*.json").Where(f => IdPattern.IsMatch(Path.GetFileNameWithoutExtension(f))).OrderDescending(StringComparer.Ordinal).ToList();
}
