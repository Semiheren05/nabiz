using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Nabiz.Core;

public static partial class ReleaseVersion
{
    [GeneratedRegex(@"^v?(\d{1,5})\.(\d{1,5})\.(\d{1,5})\z")] private static partial Regex Pattern { get; }

    /// <summary>"v1.10.0" biçimini okur. Ön sürüm ve bozuk etikette null döner.</summary>
    public static Version? Parse(string? tag)
        => tag is not null && Pattern.Match(tag) is { Success: true, Groups: var g }
            ? new(int.Parse(g[1].ValueSpan), int.Parse(g[2].ValueSpan), int.Parse(g[3].ValueSpan)) : null;
}

/// <summary>Yeni sürüme ne zaman bakılacağına ve ne zaman haber verileceğine karar verir.</summary>
public static class UpdatePolicy
{
    static readonly TimeSpan Every = TimeSpan.FromHours(24);

    public static bool ShouldCheck(DateTimeOffset now, AppSettings s)
        => s.UpdateCheck && (s.LastUpdateCheck is not { } last || now - last >= Every || last > now);

    /// <summary>Çalışandan yeni bir sürüm biliniyorsa numarası.</summary>
    public static string? Available(Version current, AppSettings s)
        => ReleaseVersion.Parse(s.LatestVersion) is { } latest && latest > current ? latest.ToString() : null;

    public static bool ShouldNotify(Version current, AppSettings s, bool gameRunning)
        => s.UpdateCheck && !gameRunning && Available(current, s) is { } v && v != s.NotifiedVersion;
}

/// <summary>Answered: sunucu yanıt verdi, bugün yeniden sormaya gerek yok.</summary>
public sealed record ReleaseCheck(bool Answered, string? Version);

/// <summary>GitHub'daki herkese açık yayın bilgisinden yalnızca sürüm numarasını okur.</summary>
public static class ReleaseClient
{
    const string Address = "https://api.github.com/repos/Semiheren05/nabiz/releases/latest";

    public static HttpClient CreateHttp(Version current, HttpMessageHandler? handler = null)
    {
        var http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1 << 20 };
        http.DefaultRequestHeaders.UserAgent.Add(new("Nabiz", current.ToString(3)));
        return http;
    }

    public static async Task<ReleaseCheck> LatestAsync(HttpClient http, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(Address, ct);
            // 404: henüz yayın yok, 403/429: GitHub sınır koydu.
            if (!response.IsSuccessStatusCode)
                return new(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests, null);
            using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            var tag = json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("tag_name", out var t)
                && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            return new(true, ReleaseVersion.Parse(tag)?.ToString());
        }
        catch (JsonException) { return new(true, null); }
        catch (Exception e) when (e is HttpRequestException or IOException || e is OperationCanceledException && !ct.IsCancellationRequested) { return new(false, null); }
    }
}
