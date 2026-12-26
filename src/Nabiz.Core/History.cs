namespace Nabiz.Core;

/// <summary>Son N değeri eskiden yeniye tutar.</summary>
public sealed class History(int capacity)
{
    readonly Queue<double?> values = new(capacity);

    public IReadOnlyList<double?> Values => [.. values];

    public void Add(double? value)
    {
        if (values.Count == capacity) values.Dequeue();
        values.Enqueue(value);
    }
}

/// <summary>Dedektifin baktığı ölçümler. Uyku ya da ağ değişimi sonrası baştan başlar.</summary>
public sealed class PingWindow
{
    static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(5);
    readonly List<PingSample> samples = [];
    string? network;

    public IReadOnlyList<PingSample> Samples => samples;

    public void Add(PingSample sample, string? networkId)
    {
        if (samples.Count > 0 && (networkId != network || sample.Time - samples[^1].Time > MaxGap))
            samples.Clear();
        network = networkId;
        if (samples.Count == LagDetective.WindowSize) samples.RemoveAt(0);
        samples.Add(sample);
    }

    public void Clear() => samples.Clear();
}
