using System.Diagnostics;

namespace Nabiz.App.Readers;

/// <summary>Etkin bağdaştırıcının anlık indirme ve yükleme hızını (Mb/sn) hesaplar.</summary>
sealed class TrafficReader
{
    string? id;
    long received, sent, at;

    public (double? Down, double? Up) Read(AdapterInfo? adapter)
    {
        if (adapter is null) { id = null; return (null, null); }

        var s = adapter.Interface.GetIPStatistics();
        var now = Stopwatch.GetTimestamp();
        var (r0, s0, t0, sameAdapter) = (received, sent, at, id == adapter.Interface.Id);
        (received, sent, at, id) = (s.BytesReceived, s.BytesSent, now, adapter.Interface.Id);

        var seconds = Stopwatch.GetElapsedTime(t0, now).TotalSeconds;
        if (!sameAdapter || seconds <= 0 || received < r0 || sent < s0) return (null, null);
        return ((received - r0) * 8 / 1e6 / seconds, (sent - s0) * 8 / 1e6 / seconds);
    }
}
