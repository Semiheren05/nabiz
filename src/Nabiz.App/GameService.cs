using System.Diagnostics;
using System.IO;
using Nabiz.App.Readers;
using Nabiz.App.Shell;
using Nabiz.Core;
using Nabiz.Core.Games;

namespace Nabiz.App;

/// <summary>Oyun öndeyken göstergeye verilen değerler.</summary>
sealed record GameSnapshot(string Game, double? Fps, string? Bottleneck);

/// <summary>Ölçülen oyun; arkadayken de doludur. Failed, FPS aracının çalışmadığını söyler.</summary>
sealed record MeasuredGame(string Name, string ReportId, bool Failed);

/// <summary>Oyunu algılar, karelerini ölçer ve raporunu yazar. FPS kapalıyken hiçbir şey okumaz.</summary>
sealed class GameService(MonitorService monitor, SettingsService settings) : IDisposable
{
    const double MinReportSeconds = 120;
    static readonly TimeSpan SaveEvery = TimeSpan.FromSeconds(60);

    readonly Lock gate = new();
    readonly CancellationTokenSource stop = new();
    readonly GameDetector detector = new();
    readonly ForegroundReader foreground = new();
    readonly PresentMonRunner runner = new();
    GameSession? session;
    ProcessReader? processes;
    (string? Name, double? Cpu) topOther;
    string? measuredExe;
    string? blocker;
    int measuredPid, tick, waited, blockerAge;
    bool failed;
    DateTimeOffset savedAt;
    ForegroundApp? lastSeen;
    GameSnapshot? current;
    Task loop = Task.CompletedTask;

    public event Action<GameReport>? Finished;
    public event Action? ReportsChanged;

    public ReportStore Reports { get; } = new(AppPaths.Games);
    public GameSnapshot? Current { get { lock (gate) return current; } }
    /// <summary>Hile koruması yüzünden ölçümü durduran program.</summary>
    public string? Blocker { get { lock (gate) return blocker; } }

    public MeasuredGame? Measured
    {
        get { lock (gate) return session is not null && detector.State == GameState.Playing ? new(session.Game, session.Id, failed) : null; }
    }
    /// <summary>Nabız dışında en son öne gelen program; "Bu bir oyun" düğmesi için.</summary>
    public ForegroundApp? LastSeen { get { lock (gate) return lastSeen; } }

    static double NowMs => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    public void Start() => loop = Task.Run(Loop);

    async Task Loop()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var ready = false;
        try
        {
            do
            {
                try
                {
                    if (!settings.Current.FpsEnabled) { if (ready) Leave(); ready = false; waited = blockerAge = 0; }
                    else if (IsBlocked()) { if (Measured is not null || measuredPid != 0) Leave(); NoteForeground(foreground.Read()); }
                    else if (ready) Step();
                    // İzin ancak oturum yenilenince değişir; sık bakmaya gerek yok.
                    else if (waited++ % 30 == 0 && FpsPermission.State == FpsAccess.Ready && PresentMonRunner.Problem() is null)
                    {
                        PresentMonRunner.CloseSession();
                        ready = true;
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException) { Log.Error("oyun", e); }
            } while (await timer.WaitForNextTickAsync(stop.Token));
        }
        catch (OperationCanceledException) { }
        Leave();
    }

    /// <summary>Açık programlara iki saniyede bir bakar; ilk bakış ölçümden öncedir.</summary>
    bool IsBlocked()
    {
        if (blockerAge++ % 2 == 0)
        {
            var names = new List<string>();
            foreach (var p in Process.GetProcesses()) using (p) names.Add(p.ProcessName);
            var found = AntiCheat.Blocker(names, settings.Current.Games);
            lock (gate) blocker = found;
        }
        return blocker is not null;
    }

    void NoteForeground(ForegroundApp? app)
    {
        if (app is null || app.ProcessId == Environment.ProcessId || app.ExeName is "explorer") return;
        lock (gate) lastSeen = app;
    }

    void Step()
    {
        var (now, ms, app, s) = (DateTimeOffset.Now, NowMs, foreground.Read(), settings.Current);
        var start = 0;
        GameSession? ended = null;
        var unwanted = false;
        NoteForeground(app);
        lock (gate)
        {
            if (measuredPid != 0 && !IsRunning(measuredPid)) detector.Exited(measuredPid);
            else detector.Observe(now, app, s.Games, s.NotGames);

            var pid = detector.Game?.ProcessId ?? 0;
            if (pid != measuredPid)
            {
                unwanted = measuredExe is not null && s.NotGames.Contains(measuredExe, StringComparer.OrdinalIgnoreCase);
                (ended, session, current, failed, measuredExe) = (session, null, null, false, detector.Game?.ExeName);
                (measuredPid, start, tick, processes, topOther) = (pid, pid, 0, null, default);
                if (pid != 0) (session, savedAt) = (new(GameDetector.DisplayName(detector.Game!), now, ms), now);
            }
        }
        if (ended is not null || start != 0) runner.Stop();
        if (ended is not null && unwanted) Discard(ended.Id);
        else if (ended is not null) Finish(ended);
        if (start != 0) runner.Start(start, OnFrame, () => { lock (gate) if (measuredPid == start) failed = true; });
        if (session is not null && detector.State == GameState.Playing) Measure(now, ms, s);
    }

    /// <summary>Yalnızca oyun sürerken, saniyede bir çalışır.</summary>
    void Measure(DateTimeOffset now, double ms, AppSettings s)
    {
        if (tick++ % 2 == 0)
        {
            processes ??= new();
            var game = detector.Game!.ExeName;
            var top = ProcessGrouping.Top(processes.Read().Where(p => !p.Name.Equals(game, StringComparison.OrdinalIgnoreCase)), SortKey.Cpu, 1);
            topOther = top.Count > 0 ? (top[0].Name, top[0].CpuPercent) : default;
        }

        GameReport? report = null;
        lock (gate)
        {
            session!.SetInFront(detector.InFront, ms);
            session.AddSystem(new(ms, monitor.Current.Hardware, topOther.Name, topOther.Cpu), s.GpuTemp.Red);
            current = detector.InFront && !failed ? new(session.Game, session.Fps(ms), session.Bottleneck(ms)) : null;
            if (now - savedAt >= SaveEvery && session.PlayedSeconds >= MinReportSeconds) (report, savedAt) = (session.Report(monitor.LagEvents), now);
        }
        if (report is not null) Save(report);
    }

    void OnFrame(Frame f)
    {
        lock (gate)
        {
            if (f.ProcessId != measuredPid || session is null) return;
            detector.FramesSeen(f.ProcessId, 1);
            session.AddFrame(f);
        }
    }

    void Finish(GameSession ended)
    {
        GameReport report;
        lock (gate)
        {
            if (ended.PlayedSeconds < MinReportSeconds) return;
            ended.Finish(settings.Current.GpuTemp.Red);
            report = ended.Report(monitor.LagEvents);
        }
        if (Save(report)) Finished?.Invoke(report);
    }

    bool Save(GameReport report)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { Reports.Save(report); break; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Dosya o an okunuyor olabilir.
                if (attempt < 3) { Thread.Sleep(100); continue; }
                Log.Error("rapor", e);
                return false;
            }
        }
        ReportsChanged?.Invoke();
        return true;
    }

    /// <summary>"Bu oyun değil" denen programın yarım raporu kalmasın.</summary>
    void Discard(string id)
    {
        try { Reports.Delete(id); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error("rapor", e); }
        ReportsChanged?.Invoke();
    }

    /// <summary>FPS kapatılınca ya da Nabız kapanınca süren oyunun raporunu yazar.</summary>
    void Leave()
    {
        GameSession? ended;
        lock (gate)
        {
            (ended, session, current) = (session, null, null);
            detector.Exited(measuredPid);
            (measuredPid, measuredExe, processes) = (0, null, null);
        }
        runner.Stop();
        if (ended is not null) Finish(ended);
    }

    static bool IsRunning(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return true; }
        catch (ArgumentException) { return false; }
    }

    public void Dispose()
    {
        stop.Cancel();
        loop.Wait(TimeSpan.FromSeconds(8));
        runner.Dispose();
    }
}
