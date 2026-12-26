namespace Nabiz.Core;

public sealed record AppSettings
{
    public const string Rings = "halkali", Single = "tek", Card = "kart", Plain = "sade";
    public static readonly IReadOnlyList<string> OverlayStyles = [Rings, Single, Card, Plain];
    public const double MinScale = 0.5, MaxScale = 2;
    public static readonly IReadOnlyList<string> KnownOverlayItems = ["fps", "ping", "cpu", "gpu", "ram", "net"];

    public Threshold Ping { get; init; } = new(50, 80);
    public Threshold CpuTemp { get; init; } = new(80, 90);
    public Threshold GpuTemp { get; init; } = new(75, 83);
    public bool Notifications { get; init; } = true;
    public bool StartWithWindows { get; init; }
    public bool CpuTempEnabled { get; init; }
    public bool OverlayVisible { get; init; } = true;
    /// <summary>Renk temasının anahtarı (Theme.All).</summary>
    public string Theme { get; init; } = Core.Theme.Default;
    /// <summary>OverlayStyles içinden biri.</summary>
    public string OverlayStyle { get; init; } = Rings;
    public double OverlayOpacity { get; init; } = 0.85;
    /// <summary>Göstergenin boyutu; 1 normal boyuttur.</summary>
    public double OverlayScale { get; init; } = 1;
    public double? OverlayX { get; init; }
    public double? OverlayY { get; init; }
    public string Hotkey { get; init; } = "Ctrl+Shift+M";
    public string[] OverlayItems { get; init; } = ["ping", "cpu", "gpu"];
    public double? SpeedDownMbps { get; init; }
    public double? SpeedUpMbps { get; init; }
    /// <summary>Yeni sürüm denetimi: son yanıtın zamanı, bilinen son sürüm ve haber verilen sürüm.</summary>
    public bool UpdateCheck { get; init; } = true;
    public DateTimeOffset? LastUpdateCheck { get; init; }
    public string? LatestVersion { get; init; }
    public string? NotifiedVersion { get; init; }
    public bool FpsEnabled { get; init; }
    public bool BottleneckLine { get; init; } = true;
    public bool GameNotifications { get; init; } = true;
    /// <summary>Kullanıcının "oyun" ve "oyun değil" dediği programlar (uzantısız exe adı).</summary>
    public string[] Games { get; init; } = [];
    public string[] NotGames { get; init; } = [];

    static string[] CleanNames(string[]? names)
        => [.. (names ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase)];

    public AppSettings MarkGame(string exe, bool isGame)
    {
        string[] Without(string[] list) => [.. list.Where(n => !n.Equals(exe, StringComparison.OrdinalIgnoreCase))];
        return this with
        {
            Games = isGame ? [.. Without(Games), exe] : Without(Games),
            NotGames = isGame ? Without(NotGames) : [.. Without(NotGames), exe],
        };
    }

    /// <summary>Geçersiz alanları varsayılana çevirir; diğerlerine dokunmaz.</summary>
    public AppSettings Normalize()
    {
        var d = new AppSettings();
        var items = (OverlayItems ?? []).Where(KnownOverlayItems.Contains).Distinct().ToArray();
        return this with
        {
            Ping = Ping is { IsValid: true } ? Ping : d.Ping,
            CpuTemp = CpuTemp is { IsValid: true } ? CpuTemp : d.CpuTemp,
            GpuTemp = GpuTemp is { IsValid: true } ? GpuTemp : d.GpuTemp,
            Theme = Core.Theme.Of(Theme).Key,
            OverlayStyle = OverlayStyles.Contains(OverlayStyle) ? OverlayStyle : d.OverlayStyle,
            OverlayOpacity = OverlayOpacity is >= 0.3 and <= 1 ? OverlayOpacity : d.OverlayOpacity,
            OverlayScale = Math.Clamp(OverlayScale, MinScale, MaxScale),
            Hotkey = Hotkey is not null && HotkeyCombo.IsValid(Hotkey) ? Hotkey : d.Hotkey,
            OverlayItems = items.Length > 0 ? items : d.OverlayItems,
            SpeedDownMbps = SpeedDownMbps > 0 ? SpeedDownMbps : null,
            SpeedUpMbps = SpeedUpMbps > 0 ? SpeedUpMbps : null,
            Games = CleanNames(Games),
            NotGames = CleanNames(NotGames),
        };
    }
}
