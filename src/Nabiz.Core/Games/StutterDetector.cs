namespace Nabiz.Core.Games;

public enum HitchKind { Stutter, FpsDrop }

/// <summary>GpuBusyRatio, yalnızca yavaş karelerde ekran kartının meşgul olduğu sürenin payıdır.</summary>
public sealed record Hitch(HitchKind Kind, double StartMs, double EndMs, double WorstFrameMs, double? GpuBusyRatio);

public sealed class StutterDetector
{
    const double LongFrameMs = 50, LongFrameFactor = 3, MedianWindowMs = 10_000, WarmUpMs = 30_000, MergeMs = 5000;
    const double DropRatio = 0.6;
    const int DropSeconds = 3, FpsWindow = 60, MinSeconds = 20;

    sealed class Pending(HitchKind kind, double start)
    {
        public readonly HitchKind Kind = kind;
        public readonly double Start = start;
        public double End = start, Worst, FrameMs, GpuMs;

        public void Add(double end, double worst, double frameMs, double gpuMs)
        {
            End = Math.Max(End, end);
            Worst = Math.Max(Worst, worst);
            FrameMs += frameMs;
            GpuMs += gpuMs;
        }
    }

    /// <summary>Bir saniyenin özeti. GpuFrameMs, ekran kartı süresi bilinen karelerin toplamıdır.</summary>
    record struct Second(double Start, double End, int Frames, double TotalMs, double Worst, double GpuFrameMs, double GpuMs)
    {
        public readonly double Fps => 1000 * Frames / TotalMs;
    }

    readonly Queue<Frame> recent = new();
    readonly Queue<double> fps = new();
    readonly List<Second> low = [];
    readonly List<Pending> pending = [];
    Second second;
    double? first;

    public void Add(Frame f, bool counted)
    {
        first ??= f.AtMs;
        if (!counted || f.FrameMs > FrameStats.MaxFrameMs)
        {
            second = default;
            low.Clear();
            return;
        }

        var ready = f.AtMs - first >= WarmUpMs;
        while (recent.TryPeek(out var old) && old.AtMs < f.AtMs - MedianWindowMs) recent.Dequeue();
        if (ready && f.FrameMs > LongFrameMs && recent.Count > 0 && f.FrameMs > LongFrameFactor * Median(recent.Select(r => r.FrameMs)))
            Report(HitchKind.Stutter, f.AtMs, f.AtMs + f.FrameMs, f.FrameMs, f.GpuBusyMs.HasValue ? f.FrameMs : 0, f.GpuBusyMs ?? 0);
        recent.Enqueue(f);

        if (second.Frames == 0) second.Start = f.AtMs;
        second = second with
        {
            End = f.AtMs + f.FrameMs, Frames = second.Frames + 1, TotalMs = second.TotalMs + f.FrameMs,
            Worst = Math.Max(second.Worst, f.FrameMs),
            GpuFrameMs = second.GpuFrameMs + (f.GpuBusyMs.HasValue ? f.FrameMs : 0), GpuMs = second.GpuMs + (f.GpuBusyMs ?? 0),
        };
        if (second.TotalMs < 1000) return;
        CloseSecond(ready);
        second = default;
    }

    void CloseSecond(bool ready)
    {
        if (ready && fps.Count >= MinSeconds && second.Fps < DropRatio * Median(fps))
        {
            low.Add(second);
            if (low.Count >= DropSeconds)
                foreach (var s in low.Count == DropSeconds ? low : low[^1..])
                    Report(HitchKind.FpsDrop, low[0].Start, s.End, s.Worst, s.GpuFrameMs, s.GpuMs);
        }
        else low.Clear();
        if (fps.Count == FpsWindow) fps.Dequeue();
        fps.Enqueue(second.Fps);
    }

    void Report(HitchKind kind, double start, double end, double worst, double gpuFrameMs, double gpuMs)
    {
        if (pending.Count == 0 || start - pending[^1].End > MergeMs) pending.Add(new(kind, start));
        pending[^1].Add(end, worst, gpuFrameMs, gpuMs);
    }

    /// <summary>Artık başka olayla birleşemeyecek olayları bir kez verir.</summary>
    public IReadOnlyList<Hitch> TakeFinished(double nowMs)
    {
        if (pending.Count == 0) return [];
        var done = pending.Where(p => nowMs - p.End > MergeMs).ToList();
        pending.RemoveAll(done.Contains);
        return [.. done.Select(p => new Hitch(p.Kind, p.Start, p.End, p.Worst, p.FrameMs > 0 ? p.GpuMs / p.FrameMs : null))];
    }

    static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted[sorted.Length / 2];
    }
}
