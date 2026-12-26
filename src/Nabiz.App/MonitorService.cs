using Microsoft.Win32;
using Nabiz.App.Readers;
using Nabiz.Core;

namespace Nabiz.App;

enum GraphMetric { Ping, CpuLoad, CpuTemp, GpuLoad, GpuTemp }

sealed record Snapshot(HardwareReading? Hardware, PingSample? Ping, Diagnosis Diagnosis,
    double? DownMbps, double? UpMbps, IReadOnlyDictionary<string, double> DiskUsedPercent)
{
    /// <summary>İki internet adresinden hızlı olanın gecikmesi.</summary>
    public double? InternetMs => Ping is null ? null
        : Ping.InternetAMs is { } a && Ping.InternetBMs is { } b ? Math.Min(a, b) : Ping.InternetAMs ?? Ping.InternetBMs;
}

/// <summary>Okuyucuları arka planda çalıştırır. Bir okuyucunun hatası ya da yavaşlığı diğerlerini etkilemez.</summary>
sealed class MonitorService(SettingsService settings) : IDisposable
{
    static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    static readonly Diagnosis Measuring = new(Verdict.Measuring, "Ölçülüyor…", null, null);
    static readonly Diagnosis Paused = new(Verdict.Measuring, "Hız testi sürüyor…", null, null);

    readonly Lock gate = new();
    readonly CancellationTokenSource stop = new();
    readonly PingWindow window = new();
    readonly LagLog lagLog = new();
    readonly AlertEngine alerts = new();
    readonly Dictionary<GraphMetric, History> history =
        Enum.GetValues<GraphMetric>().ToDictionary(m => m, _ => new History(300));
    Snapshot current = new(null, null, Measuring, null, null, new Dictionary<string, double>());
    bool paused;
    Task[] loops = [];

    public event Action<AlertMetric, double>? AlertRaised;

    public Snapshot Current { get { lock (gate) return current; } }
    public IReadOnlyList<LagEvent> LagEvents { get { lock (gate) return [.. lagLog.Events]; } }
    public IReadOnlyList<double?> HistoryOf(GraphMetric m) { lock (gate) return history[m].Values; }

    /// <summary>Hız testi sırasında dedektif ve gecikme uyarısı durur.</summary>
    public bool PauseDetective
    {
        get { lock (gate) return paused; }
        set { lock (gate) { paused = value; Restart(); } }
    }

    public void Start()
    {
        SystemEvents.PowerModeChanged += OnPower;
        loops = [Task.Run(HardwareLoop), Task.Run(NetworkLoop), Task.Run(DiskLoop), Task.Run(MemoryLoop)];
    }

    void OnPower(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) lock (gate) Restart();
    }

    void Restart()
    {
        window.Clear();
        lagLog.Reset();
        current = current with { Diagnosis = paused ? Paused : Measuring };
    }

    async Task HardwareLoop()
    {
        using var reader = new HardwareReader();
        await Loop("donanım", Second, () =>
        {
            var r = reader.Read();
            Publish(settings.Current.CpuTempEnabled ? r : r with { CpuTemp = null });
            return Task.CompletedTask;
        }, () => Publish(null));
    }

    void Publish(HardwareReading? r)
    {
        lock (gate)
        {
            current = current with { Hardware = r };
            history[GraphMetric.CpuLoad].Add(r?.CpuLoad);
            history[GraphMetric.CpuTemp].Add(r?.CpuTemp);
            history[GraphMetric.GpuLoad].Add(r?.GpuLoad);
            history[GraphMetric.GpuTemp].Add(r?.GpuTemp);
        }
        CheckAlert(AlertMetric.CpuTemp, r?.CpuTemp, settings.Current.CpuTemp);
        CheckAlert(AlertMetric.GpuTemp, r?.GpuTemp, settings.Current.GpuTemp);
    }

    async Task NetworkLoop()
    {
        using var adapters = new ActiveAdapter();
        using var pings = new PingReader();
        var traffic = new TrafficReader();
        await Loop("ağ", Second, async () =>
        {
            var adapter = adapters.Current;
            double? down = null, up = null;
            try { (down, up) = traffic.Read(adapter); }
            catch (System.Net.NetworkInformation.NetworkInformationException e) { Log.Error("trafik", e); }
            var (g, a, b) = adapter is null ? (null, null, null) : await pings.ReadAsync(adapter.Gateway);
            Publish(new(DateTimeOffset.Now, adapter is not null, adapter?.IsWireless ?? false, g, a, b, down ?? 0, up ?? 0),
                adapter?.NetworkId, down, up);
        }, () => { lock (gate) { Restart(); current = current with { Ping = null, DownMbps = null, UpMbps = null }; history[GraphMetric.Ping].Add(null); } });
    }

    void Publish(PingSample sample, string? networkId, double? down, double? up)
    {
        var s = settings.Current;
        double? ms;
        lock (gate)
        {
            var diagnosis = Paused;
            if (!paused)
            {
                window.Add(sample, networkId);
                diagnosis = LagDetective.Evaluate(window.Samples, s.Ping.Red, s.SpeedDownMbps, s.SpeedUpMbps);
                lagLog.Observe(sample.Time, diagnosis);
            }
            current = current with { Ping = sample, Diagnosis = diagnosis, DownMbps = down, UpMbps = up };
            ms = current.InternetMs;
            history[GraphMetric.Ping].Add(ms);
            if (paused) ms = null;
        }
        CheckAlert(AlertMetric.Ping, ms, s.Ping);
    }

    Task DiskLoop() => Loop("disk", TimeSpan.FromSeconds(60), () =>
    {
        var disks = DiskReader.Read();
        lock (gate) current = current with { DiskUsedPercent = disks };
        return Task.CompletedTask;
    }, () => { });

    /// <summary>Program çok az bellek ayırdığı için .NET çöpü saatlerce toplamayabiliyor; kullanım 200 MB'a çıkıyordu.</summary>
    Task MemoryLoop() => Loop("bellek", TimeSpan.FromMinutes(5), () =>
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        return Task.CompletedTask;
    }, () => { });

    void CheckAlert(AlertMetric metric, double? value, Threshold threshold)
    {
        bool raise;
        lock (gate) raise = alerts.Observe(metric, DateTimeOffset.Now, value, threshold);
        if (raise) AlertRaised?.Invoke(metric, value!.Value);
    }

    async Task Loop(string name, TimeSpan period, Func<Task> work, Action onError)
    {
        using var timer = new PeriodicTimer(period);
        try
        {
            do
            {
                try { await work(); }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    Log.Error(name, e);
                    onError();
                }
            } while (await timer.WaitForNextTickAsync(stop.Token));
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPower;
        stop.Cancel();
        try { Task.WaitAll(loops, TimeSpan.FromSeconds(3)); }
        catch (AggregateException e) { Log.Error("kapanış", e.InnerException ?? e); }
    }
}
