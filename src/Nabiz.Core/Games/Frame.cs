using System.Globalization;

namespace Nabiz.Core.Games;

/// <summary>Oyunun sunduğu bir kare. AtMs, Windows performans sayacının milisaniye karşılığıdır.</summary>
public readonly record struct Frame(int ProcessId, string SwapChain, double AtMs, double FrameMs, double? GpuBusyMs);

/// <summary>PresentMon satırlarını çözer. Sütunlar yerine değil adına göre bulunur.</summary>
public sealed class FrameCsv
{
    int pid, chain, at, frame, gpu;
    bool started;

    public bool HeaderValid { get; private set; }

    /// <summary>Başlıkta ve okunamayan satırda null döner.</summary>
    public Frame? Parse(string line)
    {
        var cells = line.Split(',');
        if (!started)
        {
            started = true;
            cells[0] = cells[0].TrimStart('\uFEFF');
            int Column(string name) => Array.IndexOf(cells, name);
            (pid, chain, at) = (Column("ProcessID"), Column("SwapChainAddress"), Column("CPUStartQPCTimeInMs"));
            (frame, gpu) = (Column("MsBetweenPresents"), Column("MsGPUBusy"));
            HeaderValid = pid >= 0 && chain >= 0 && at >= 0 && frame >= 0;
            return null;
        }
        if (!HeaderValid || cells.Length <= Math.Max(Math.Max(pid, chain), Math.Max(at, frame))) return null;
        if (!int.TryParse(cells[pid], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || Number(cells[at]) is not { } time || Number(cells[frame]) is not { } ms || ms < 0) return null;
        return new(id, cells[chain], time, ms, gpu >= 0 && gpu < cells.Length ? Number(cells[gpu]) : null);
    }

    static double? Number(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : null;
}
