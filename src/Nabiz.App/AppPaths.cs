using System.IO;

namespace Nabiz.App;

static class AppPaths
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nabiz");
    public static readonly string Settings = Path.Combine(Folder, "ayarlar.json");
    public static readonly string Log = Path.Combine(Folder, "gunluk.txt");
    public static readonly string Games = Path.Combine(Folder, "oyunlar");
}

/// <summary>En fazla 1 MB'lık basit hata günlüğü. Art arda aynı hata bir kez yazılır.</summary>
static class Log
{
    const long MaxBytes = 1_000_000;
    static readonly Lock Gate = new();
    static readonly Dictionary<string, string> Last = [];

    public static void Error(string source, Exception e)
    {
        lock (Gate)
        {
            var text = $"{e.GetType().Name}: {e.Message}";
            if (Last.TryGetValue(source, out var previous) && previous == text) return;
            Last[source] = text;
            try
            {
                Directory.CreateDirectory(AppPaths.Folder);
                if (new FileInfo(AppPaths.Log) is { Exists: true, Length: > MaxBytes }) File.Delete(AppPaths.Log);
                File.AppendAllText(AppPaths.Log, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{source}] {text}{Environment.NewLine}");
            }
            catch (Exception io) when (io is IOException or UnauthorizedAccessException) { }
        }
    }
}
