using System.ComponentModel;
using System.Diagnostics;
using Nabiz.Core;

namespace Nabiz.App.Readers;

/// <summary>Süreçlerin kullanımını iki okuma arasındaki farktan hesaplar; ilk okuma boş döner.</summary>
sealed class ProcessReader
{
    const string Category = "GPU Engine", Counter = "Utilization Percentage";
    Dictionary<(int Pid, string Name), TimeSpan> lastCpu = [];
    HashSet<(int Pid, string Name)> denied = [];
    Dictionary<string, CounterSample> lastGpu = [];
    long at;

    public IReadOnlyList<ProcessUsage> Read()
    {
        var now = Stopwatch.GetTimestamp();
        var available = Stopwatch.GetElapsedTime(at, now).TotalMilliseconds * Environment.ProcessorCount;
        var first = at == 0;
        at = now;

        var gpu = ReadGpu();
        var cpu = new Dictionary<(int, string), TimeSpan>();
        var stillDenied = new HashSet<(int, string)>();
        var result = new List<ProcessUsage>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                if (p.Id == 0) continue;
                var key = (p.Id, p.ProcessName);
                if (denied.Contains(key)) { stillDenied.Add(key); continue; }
                try
                {
                    var total = p.TotalProcessorTime;
                    cpu[key] = total;
                    if (lastCpu.TryGetValue(key, out var before))
                        result.Add(new(p.ProcessName, 100 * (total - before).TotalMilliseconds / available,
                            p.PrivateMemorySize64 / 1048576.0, gpu is null ? null : gpu.GetValueOrDefault(p.Id)));
                }
                catch (Win32Exception) { stillDenied.Add(key); }
                catch (InvalidOperationException) { } // süreç bu arada kapanmış
            }
        }
        (lastCpu, denied) = (cpu, stillDenied);
        return first ? [] : result;
    }

    /// <summary>Her sürecin en yoğun ekran kartı motoru. Sayaç yoksa null.</summary>
    Dictionary<int, double>? ReadGpu()
    {
        try
        {
            if (new PerformanceCounterCategory(Category).ReadCategory()[Counter] is not { } data) return null;
            var samples = new Dictionary<string, CounterSample>();
            var result = new Dictionary<int, double>();
            foreach (InstanceData d in data.Values)
            {
                samples[d.InstanceName] = d.Sample;
                // Ad örneği: pid_1234_luid_0x0_0x1_phys_0_eng_0_engtype_3D
                var parts = d.InstanceName.Split('_');
                if (parts.Length < 2 || !int.TryParse(parts[1], out var pid)
                    || !lastGpu.TryGetValue(d.InstanceName, out var before)) continue;
                var value = Math.Clamp(CounterSample.Calculate(before, d.Sample), 0, 100);
                result[pid] = Math.Max(result.GetValueOrDefault(pid), value);
            }
            lastGpu = samples;
            return result;
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or UnauthorizedAccessException)
        {
            Log.Error("gpu sayaçları", e);
            return null;
        }
    }
}
