using System.Text.RegularExpressions;

namespace Nabiz.Core;

/// <summary>Kaldırırken ayarları ve raporları siler. Yönetici yetkisiyle çalıştığı için yalnızca Nabız'ın kendi dosyalarına dokunur.</summary>
public static partial class DataFolder
{
    [GeneratedRegex(@"^(ayarlar(\.bozuk)?\.json|gunluk\.txt)(\.tmp)?\z")] private static partial Regex Own { get; }
    [GeneratedRegex(@"^\d{8}-\d{6}\.json(\.tmp)?\z")] private static partial Regex Report { get; }

    public static void Delete(string folder)
    {
        if (!IsPlain(folder)) return;
        Clean(Path.Combine(folder, "oyunlar"), Report);
        Clean(folder, Own);
    }

    static void Clean(string folder, Regex names)
    {
        if (!IsPlain(folder)) return;
        foreach (var file in Directory.GetFiles(folder).Where(f => names.IsMatch(Path.GetFileName(f)))) File.Delete(file);
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    /// <summary>Başka yere yönlendirilmiş klasörün içi bize ait değildir.</summary>
    static bool IsPlain(string folder)
        => new DirectoryInfo(folder) is { Exists: true } d && !d.Attributes.HasFlag(FileAttributes.ReparsePoint);
}
