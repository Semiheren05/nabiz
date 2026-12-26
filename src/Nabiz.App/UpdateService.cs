using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using Nabiz.Core;

namespace Nabiz.App;

/// <summary>Günde bir kez yeni sürüm var mı diye bakar. Hiçbir şey indirmez.</summary>
sealed class UpdateService(SettingsService settings, Func<bool> gameRunning) : IDisposable
{
    const string DownloadPage = "https://github.com/Semiheren05/nabiz/releases/latest";
    static readonly TimeSpan RetryAfterError = TimeSpan.FromHours(1);
    readonly CancellationTokenSource stop = new();

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version is { } v ? new(v.Major, v.Minor, v.Build) : new(0, 0, 0);

    public event Action<string>? Available;

    public void Start() => _ = Task.Run(Loop);

    async Task Loop()
    {
        // İlk dakika açılışa karışma.
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        using var http = ReleaseClient.CreateHttp(Current);
        var retryAt = DateTimeOffset.MinValue;
        try
        {
            while (await timer.WaitForNextTickAsync(stop.Token))
            {
                try
                {
                    var now = DateTimeOffset.Now;
                    if (now >= retryAt && UpdatePolicy.ShouldCheck(now, settings.Current)) retryAt = await Check(http, now) ? DateTimeOffset.MinValue : now + RetryAfterError;
                    if (!UpdatePolicy.ShouldNotify(Current, settings.Current, gameRunning())) continue;
                    var version = UpdatePolicy.Available(Current, settings.Current)!;
                    settings.Update(s => s with { NotifiedVersion = version });
                    Available?.Invoke(version);
                }
                catch (Exception e) when (e is not OperationCanceledException) { Log.Error("sürüm denetimi", e); retryAt = DateTimeOffset.Now + RetryAfterError; }
            }
        }
        catch (OperationCanceledException) { }
    }

    async Task<bool> Check(HttpClient http, DateTimeOffset now)
    {
        var result = await ReleaseClient.LatestAsync(http, stop.Token);
        if (result.Answered) settings.Update(s => s with { LastUpdateCheck = now, LatestVersion = result.Version ?? s.LatestVersion });
        return result.Answered;
    }

    public static void OpenDownloadPage()
    {
        try { Process.Start(new ProcessStartInfo(DownloadPage) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception e) { Log.Error("tarayıcı", e); }
    }

    public void Dispose() => stop.Cancel();
}
