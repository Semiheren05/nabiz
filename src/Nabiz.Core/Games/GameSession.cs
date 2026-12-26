namespace Nabiz.Core.Games;

/// <summary>Bir oyunun baştan sona ölçümü. Zamanlar Windows performans sayacının milisaniyesidir.</summary>
public sealed class GameSession(string game, DateTimeOffset start, double startMs)
{
    const double ReturnMs = 5000, KeepSamplesMs = 5 * 60_000;
    const int MaxHitches = 50, MaxHitchTimes = 2000;

    readonly FrameStats stats = new();
    readonly LiveFps live = new();
    readonly StutterDetector stutters = new();
    readonly BottleneckMeter bottleneck = new();
    readonly Queue<SystemSample> samples = new();
    readonly List<ReportEvent> hitches = [];
    readonly List<DateTimeOffset> hitchTimes = [];
    // Kareler 1-2 sn geç gelir; önde olup olmadığına karenin kendi zamanında bakılır.
    readonly List<(double At, bool InFront)> focus = [(startMs, true)];
    // Öndeki pencereye saniyede bir bakılır. Kare, oyunun hâlâ önde olduğu görülene kadar bekler.
    readonly Queue<Frame> held = new();
    double? seenInFront;
    double? maxGpu, maxCpu;
    double gpuTempRed = double.PositiveInfinity;
    int hitchCount, dropCount;

    public string Id => GameReport.NewId(start);
    public string Game => game;
    public double PlayedSeconds => stats.Seconds;

    public void AddFrame(Frame f)
    {
        live.Add(f);
        if (f.SwapChain == live.MainSwapChain) held.Enqueue(f);
    }

    void Release(double untilMs)
    {
        while (held.TryPeek(out var f) && f.AtMs + f.FrameMs <= untilMs) Process(held.Dequeue());
    }

    void Process(Frame f)
    {
        var counted = IsCounted(f);
        if (counted && f.FrameMs <= FrameStats.MaxFrameMs)
        {
            stats.Add(f.FrameMs);
            bottleneck.Add(f);
        }
        stutters.Add(f, counted);
        Collect(f.AtMs);
    }

    bool IsCounted(Frame f)
    {
        for (var i = focus.Count - 1; i >= 0; i--)
            if (focus[i].At < f.AtMs + f.FrameMs) return focus[i].InFront && f.AtMs - focus[i].At >= ReturnMs;
        return false;
    }

    void Collect(double nowMs)
    {
        foreach (var h in stutters.TakeFinished(nowMs))
        {
            var drop = h.Kind == HitchKind.FpsDrop;
            var at = start + TimeSpan.FromMilliseconds(h.StartMs - startMs);
            if (drop) dropCount++; else hitchCount++;
            if (!drop && hitchTimes.Count < MaxHitchTimes) hitchTimes.Add(at);
            if (hitches.Count < MaxHitches)
                hitches.Add(new(at, (drop ? GameReport.DropPrefix : "") + CauseFinder.Find(h, samples, gpuTempRed)));
        }
    }

    public void AddSystem(SystemSample s, double gpuRed = double.PositiveInfinity)
    {
        gpuTempRed = gpuRed;
        while (samples.TryPeek(out var old) && old.AtMs < s.AtMs - KeepSamplesMs) samples.Dequeue();
        samples.Enqueue(s);
        if (!focus[^1].InFront || s.Hardware is not { } h) return;
        maxGpu = Max(maxGpu, h.GpuTemp);
        maxCpu = Max(maxCpu, h.CpuTemp);
    }

    static double? Max(double? a, double? b) => a is null ? b : b is null ? a : Math.Max(a.Value, b.Value);

    /// <summary>Oyun arkaya geçtiyse, önde görüldüğü son andan beri geçen süre de sayılmaz.</summary>
    public void SetInFront(bool inFront, double nowMs)
    {
        if (focus[^1].InFront != inFront)
        {
            if (focus.Count > 20) focus.RemoveAt(0);
            focus.Add((inFront ? nowMs : seenInFront ?? startMs, inFront));
        }
        if (inFront) seenInFront = nowMs;
        Release(nowMs);
    }

    public double? Fps(double nowMs) => live.Fps(nowMs);
    public string? Bottleneck(double nowMs) => bottleneck.Text(nowMs);

    /// <summary>Oyun kapanınca, bekleyen son olayları da rapora katar.</summary>
    public void Finish(double gpuRed)
    {
        gpuTempRed = gpuRed;
        Collect(double.PositiveInfinity);
    }

    public GameReport Report(IReadOnlyList<LagEvent> lagEvents) => new(Id, game, start, stats.Seconds,
        stats.AverageFps, stats.LowFps, maxGpu, maxCpu, hitchCount, [.. hitches],
        [.. lagEvents.Where(e => e.Time >= start).OrderBy(e => e.Time).Select(e => new ReportEvent(e.Time, e.Text))], dropCount,
        start + TimeSpan.FromMilliseconds((seenInFront ?? startMs) - startMs), [.. hitchTimes]);
}
