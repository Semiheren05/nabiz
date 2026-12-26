namespace Nabiz.Core.Games;

/// <summary>Bir anın sistem ölçümü. TopOtherProgram, oyun dışında işlemciyi en çok kullanan programdır.</summary>
public sealed record SystemSample(double AtMs, HardwareReading? Hardware, string? TopOtherProgram, double? TopOtherCpu);

public static class CauseFinder
{
    public const double BeforeMs = 5000, AfterMs = 1000;

    /// <summary>Olay sırasındaki ölçümlere bakıp en olası nedeni söyler.</summary>
    public static string Find(Hitch h, IEnumerable<SystemSample> samples, double gpuTempRed)
    {
        var near = samples.Where(s => s.AtMs >= h.StartMs - BeforeMs && s.AtMs <= h.EndMs + AfterMs).ToList();
        bool Any(Func<HardwareReading, bool> test) => near.Any(s => s.Hardware is { } r && test(r));

        if (Any(r => r.GpuMemUsedMb >= 0.95 * r.GpuMemTotalMb)) return "Ekran kartı belleği dolmuştu";
        if (Any(r => r.RamUsedGb >= 0.95 * r.RamTotalGb)) return "RAM dolmuştu";
        if (near.Where(s => s.TopOtherCpu >= 25).MaxBy(s => s.TopOtherCpu) is { } busy) return $"{busy.TopOtherProgram} işlemciyi yoruyordu";
        if (Any(r => r.GpuTemp >= gpuTempRed)) return "Ekran kartı çok sıcaktı, yavaşlamış olabilir";
        return h.GpuBusyRatio switch
        {
            >= 0.8 => "Ekran kartı yetişemedi",
            < 0.5 => "İşlemci ya da oyunun kendisi bekletti",
            _ => "Neden belli değil",
        };
    }
}

/// <summary>Son 10 saniyede oyunu neyin sınırladığını yorumlar.</summary>
public sealed class BottleneckMeter
{
    const double WindowMs = 10_000, SilenceMs = 6000;
    readonly Queue<Frame> window = new();
    double frameMs, gpuMs;
    double? first, last, changedAt;
    string? text;

    public void Add(Frame f)
    {
        if (f.GpuBusyMs is not { } gpu) return;
        // Ara verildiyse (alt-tab, uyku) eski kareler yoruma katılmaz.
        if (f.AtMs - last > 5000) Reset();
        first ??= f.AtMs;
        last = f.AtMs;
        window.Enqueue(f);
        frameMs += f.FrameMs;
        gpuMs += gpu;
        while (window.Peek().AtMs < f.AtMs - WindowMs)
        {
            var old = window.Dequeue();
            frameMs -= old.FrameMs;
            gpuMs -= old.GpuBusyMs!.Value;
        }
    }

    public void Reset()
    {
        window.Clear();
        (frameMs, gpuMs, first, last, changedAt, text) = (0, 0, null, null, null, null);
    }

    public string? Text(double nowMs)
    {
        if (first is null || nowMs - first < WindowMs || nowMs - last > SilenceMs || frameMs <= 0) return null;
        if (changedAt is not null && nowMs - changedAt < WindowMs) return text;
        changedAt = nowMs;
        return text = Math.Round(gpuMs / frameMs, 4) switch
        {
            >= 0.9 => "Seni ekran kartı sınırlıyor",
            < 0.7 => "Ekran kartında boşluk var: işlemci ya da FPS sınırı",
            _ => null,
        };
    }
}
