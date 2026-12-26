namespace Nabiz.Core;

public sealed record LagEvent(DateTimeOffset Time, string Text);

/// <summary>Bağlantı iyiden kötüye geçtiğinde kayıt tutar.</summary>
public sealed class LagLog
{
    const int MaxEvents = 50;
    static readonly TimeSpan Calm = TimeSpan.FromSeconds(30);

    readonly List<LagEvent> events = [];
    DateTimeOffset? goodSince;
    bool armed, cooling;

    /// <summary>Yeniden eskiye doğru kayıtlar.</summary>
    public IReadOnlyList<LagEvent> Events => events;

    public void Observe(DateTimeOffset now, Diagnosis d)
    {
        if (d.Verdict == Verdict.Good)
        {
            goodSince ??= now;
            if (cooling && now - goodSince < Calm) return;
            cooling = false;
            armed = true;
            return;
        }

        if (d.IsBad)
        {
            if (armed)
            {
                events.Insert(0, new(now, d.Text));
                if (events.Count > MaxEvents) events.RemoveAt(MaxEvents);
            }
            cooling = true;
        }
        armed = false;
        goodSince = null;
    }

    /// <summary>Uyku gibi kesintilerden sonra çağrılır. Eski kayıtlar kalır.</summary>
    public void Reset()
    {
        armed = cooling = false;
        goodSince = null;
    }
}
