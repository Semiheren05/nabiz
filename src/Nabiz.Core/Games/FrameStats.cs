namespace Nabiz.Core.Games;

/// <summary>Kareleri saklamadan, 0,1 ms'lik dilimlerle özetler.</summary>
public sealed class FrameStats
{
    public const double MaxFrameMs = 3000;
    readonly int[] buckets = new int[(int)(MaxFrameMs * 10) + 1];
    double totalMs;

    public long Count { get; private set; }
    public double Seconds => totalMs / 1000;
    public double? AverageFps => totalMs > 0 ? 1000 * Count / totalMs : null;

    public void Add(double frameMs)
    {
        buckets[(int)Math.Clamp(Math.Round(frameMs * 10), 0, buckets.Length - 1)]++;
        Count++;
        totalMs += frameMs;
    }

    /// <summary>En yavaş %1'lik karelerin ortalama FPS'i.</summary>
    public double? LowFps
    {
        get
        {
            var wanted = (Count + 99) / 100;
            var (left, sum) = (wanted, 0.0);
            for (var i = buckets.Length - 1; i > 0 && left > 0; i--)
            {
                var take = Math.Min(left, buckets[i]);
                sum += take * i / 10.0;
                left -= take;
            }
            return sum > 0 ? 1000 * wanted / sum : null;
        }
    }
}

/// <summary>Anlık FPS. Oyunun birden çok görüntü zinciri varsa en çok kare vereni izler.</summary>
public sealed class LiveFps
{
    const double WindowMs = 1000, SilenceMs = 4000, MemoryMs = 10_000;

    sealed class Chain
    {
        public readonly Queue<Frame> Window = new();
        double score, at;

        public void Add(Frame f)
        {
            Window.Enqueue(f);
            (score, at) = (ScoreAt(f.AtMs) + 1, f.AtMs);
        }

        /// <summary>Son 10 saniye ağırlıklı kare sayısı; kısa bir duraklama sırayı değiştirmez.</summary>
        public double ScoreAt(double now) => score * Math.Exp(Math.Min(0, at - now) / MemoryMs);
    }

    readonly Dictionary<string, Chain> chains = [];
    double last = double.NegativeInfinity;

    public string? MainSwapChain { get; private set; }

    public void Add(Frame f)
    {
        last = Math.Max(last, f.AtMs);
        if (!chains.TryGetValue(f.SwapChain, out var own)) chains[f.SwapChain] = own = new();
        own.Add(f);
        foreach (var (name, chain) in chains)
        {
            while (chain.Window.TryPeek(out var old) && old.AtMs <= last - WindowMs) chain.Window.Dequeue();
            if (chain.Window.Count == 0 && chain.ScoreAt(last) < 0.5) chains.Remove(name);
        }
        var main = MainSwapChain is not null && chains.TryGetValue(MainSwapChain, out var m) ? m.ScoreAt(last) : 0;
        // Eşitliğe yakın sayılarda zincirler arasında gidip gelmesin.
        if (own.ScoreAt(last) > main * 1.2) MainSwapChain = f.SwapChain;
    }

    /// <summary>Satırlar 1-2 sn geç geldiği için süre, gelen son kareden geriye ölçülür.</summary>
    public double? Fps(double nowMs)
    {
        if (nowMs - last > SilenceMs || MainSwapChain is null || !chains.TryGetValue(MainSwapChain, out var chain)) return null;
        var frames = chain.Window;
        var total = frames.Sum(f => f.FrameMs);
        return total > 0 ? 1000 * frames.Count / total : null;
    }
}
