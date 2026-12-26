namespace Nabiz.Core.Games;

/// <summary>Öndeki pencere. ExeName uzantısızdır.</summary>
public sealed record ForegroundApp(int ProcessId, string ExeName, string? Description, string Title, bool CoversScreen);

public enum GameState { None, Candidate, Playing }

/// <summary>Öndeki programın oyun olup olmadığına karar verir. Son sözü kare üretip üretmediği söyler.</summary>
public sealed class GameDetector
{
    static readonly TimeSpan Settle = TimeSpan.FromSeconds(5), FrameWait = TimeSpan.FromSeconds(10), Retry = TimeSpan.FromSeconds(30);
    const int NeededFrames = 30;

    static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "msedgewebview2",
        "vlc", "mpc-hc", "mpc-hc64", "mpv", "PotPlayerMini64", "Microsoft.Media.Player", "Video.UI", "Photos", "Spotify", "Netflix",
        "explorer", "LockApp", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "ShellHost", "TextInputHost",
        "ApplicationFrameHost", "SystemSettings", "WindowsTerminal", "mstsc", "ScreenClippingHost", "SnippingTool",
        "Nabiz.App", "Code", "devenv", "Discord", "WhatsApp.Root", "Teams", "ms-teams", "Zoom", "POWERPNT", "obs64",
        "NVIDIA Overlay", "NVIDIA App", "wallpaper32", "wallpaper64", "steam", "steamwebhelper", "EpicGamesLauncher", "FACEIT",
    };

    int pendingPid;
    DateTimeOffset pendingSince, candidateSince, retryAt;
    int frames;

    public GameState State { get; private set; }
    public ForegroundApp? Game { get; private set; }
    public bool InFront { get; private set; }

    public void Observe(DateTimeOffset now, ForegroundApp? app, IReadOnlyCollection<string> games, IReadOnlyCollection<string> notGames)
    {
        if (State == GameState.Playing)
        {
            if (Contains(notGames, Game!.ExeName)) Clear();
            else InFront = app?.ProcessId == Game.ProcessId;
            return;
        }

        if (app is null || !IsEligible(app, games, notGames))
        {
            Clear();
            pendingPid = 0;
            return;
        }
        if (app.ProcessId != pendingPid)
        {
            Clear();
            (pendingPid, pendingSince, retryAt) = (app.ProcessId, now, now);
        }

        if (State == GameState.Candidate)
        {
            if (now - candidateSince < FrameWait) return;
            Clear();
            retryAt = now + Retry;
        }
        else if (now - pendingSince >= Settle && now >= retryAt)
            (State, Game, candidateSince, frames) = (GameState.Candidate, app, now, 0);
    }

    public void FramesSeen(int processId, int count)
    {
        if (State != GameState.Candidate || processId != Game!.ProcessId || (frames += count) < NeededFrames) return;
        State = GameState.Playing;
        InFront = true;
    }

    public void Exited(int processId)
    {
        if (Game?.ProcessId != processId) return;
        Clear();
        pendingPid = 0;
    }

    void Clear() => (State, Game, InFront, frames) = (GameState.None, null, false, 0);

    static bool IsEligible(ForegroundApp app, IReadOnlyCollection<string> games, IReadOnlyCollection<string> notGames)
    {
        if (Contains(notGames, app.ExeName) || AntiCheat.IsProtected(app.ExeName) && !Contains(games, app.ExeName)) return false;
        // Aynı adla çalışan bütün Java programları oyun sayılmasın.
        if (IsJava(app)) return app.Title.Length > 0 && (app.CoversScreen || Contains(games, app.ExeName) && IsMinecraft(app.Title));
        return Contains(games, app.ExeName) || app.CoversScreen && !Excluded.Contains(app.ExeName);
    }

    static bool Contains(IReadOnlyCollection<string> list, string exe) => list.Contains(exe, StringComparer.OrdinalIgnoreCase);
    static bool IsJava(ForegroundApp app) => app.ExeName.Equals("javaw", StringComparison.OrdinalIgnoreCase) || app.ExeName.Equals("java", StringComparison.OrdinalIgnoreCase);
    static bool IsMinecraft(string title) => title.StartsWith("Minecraft", StringComparison.Ordinal);

    public static string DisplayName(ForegroundApp app)
    {
        if (IsJava(app) && app.Title.Length > 0) return IsMinecraft(app.Title) ? "Minecraft" : app.Title;
        return new[] { app.Description, app.Title }.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))?.Trim() ?? app.ExeName;
    }
}
