using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;

namespace Nabiz.App.Readers;

/// <summary>Cloudflare sunucusuyla indirme ve yükleme hızını ölçer.</summary>
sealed class SpeedTest
{
    const string Host = "https://speed.cloudflare.com";
    const int Connections = 4, ChunkBytes = 10_000_000;
    static readonly TimeSpan Length = TimeSpan.FromSeconds(10), WarmUp = TimeSpan.FromSeconds(2);

    /// <summary>Ölçülemeyen yön null döner. Kullanıcı iptalinde OperationCanceledException fırlatır.</summary>
    public async Task<(double? Down, double? Up)> RunAsync(IProgress<(bool Upload, double Mbps)> mbps, CancellationToken ct)
    {
        using var http = new HttpClient();
        var down = await Measure(Download, v => mbps.Report((false, v)), ct);
        var up = await Measure(Upload, v => mbps.Report((true, v)), ct);
        return (down, up);

        async Task Download(Action<int> count, CancellationToken token)
        {
            using var response = await http.GetAsync($"{Host}/__down?bytes={ChunkBytes}", HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(token);
            var buffer = new byte[81920];
            int n;
            while ((n = await stream.ReadAsync(buffer, token)) > 0) count(n);
        }

        async Task Upload(Action<int> count, CancellationToken token)
        {
            using var response = await http.PostAsync($"{Host}/__up", new CountingContent(ChunkBytes, count), token);
            response.EnsureSuccessStatusCode();
        }
    }

    static async Task<double?> Measure(Func<Action<int>, CancellationToken, Task> transfer, Action<double> progress, CancellationToken ct)
    {
        long bytes = 0;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Length);
        var workers = Enumerable.Range(0, Connections).Select(_ => Worker()).ToArray();
        var all = Task.WhenAll(workers);

        await Task.WhenAny(all, Task.Delay(WarmUp, ct));
        ct.ThrowIfCancellationRequested();
        var start = Interlocked.Read(ref bytes);
        var clock = Stopwatch.StartNew();
        double speed = 0;
        while (!all.IsCompleted)
        {
            await Task.WhenAny(all, Task.Delay(250, CancellationToken.None));
            if (limit.IsCancellationRequested) break;
            speed = (Interlocked.Read(ref bytes) - start) * 8 / 1e6 / clock.Elapsed.TotalSeconds;
            progress(speed);
        }
        var succeeded = (await all).Any(ok => ok);
        ct.ThrowIfCancellationRequested();
        return succeeded && speed > 0 ? speed : null;

        async Task<bool> Worker()
        {
            try
            {
                while (true) await transfer(n => Interlocked.Add(ref bytes, n), limit.Token);
            }
            catch (OperationCanceledException) { return true; }
            catch (Exception e) when (e is HttpRequestException or IOException)
            {
                // Süre dolunca bağlantı ağ hatası olarak da kapanabilir.
                if (limit.IsCancellationRequested) return true;
                Log.Error("hız testi", e);
                return false;
            }
        }
    }

    sealed class CountingContent(int length, Action<int> count) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct)
        {
            var buffer = new byte[65536];
            for (var left = length; left > 0;)
            {
                var n = Math.Min(left, buffer.Length);
                await stream.WriteAsync(buffer.AsMemory(0, n), ct);
                count(n);
                left -= n;
            }
        }

        protected override bool TryComputeLength(out long size) { size = length; return true; }
    }
}
