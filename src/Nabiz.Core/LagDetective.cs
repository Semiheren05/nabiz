namespace Nabiz.Core;

public enum Verdict { NoNetwork, Measuring, Good, BadUnknownSource, BadTrafficHeavy, BadLocal, BadProvider }

public sealed record Diagnosis(Verdict Verdict, string Text, LinkStats? Gateway, LinkStats? Internet)
{
    public bool IsBad => Verdict >= Verdict.BadUnknownSource;
}

/// <summary>Son ölçümlere bakıp bağlantı sorununun büyük ihtimalle nerede olduğunu söyler.</summary>
public static class LagDetective
{
    public const int WindowSize = 60;
    const int MinSamples = 20, TrafficSamples = 5;
    const double MaxLoss = 0.05, HeavyTraffic = 0.7;

    public static Diagnosis Evaluate(IReadOnlyList<PingSample> window, double internetLimitMs,
        double? speedDownMbps, double? speedUpMbps)
    {
        var recent = window.TakeLast(WindowSize).ToArray();
        if (recent.Length > 0 && !recent[^1].AdapterConnected)
            return new(Verdict.NoNetwork, "Ağ bağlantısı yok", null, null);

        var gateway = LinkStats.From(recent.Select(s => s.GatewayMs).ToArray());
        var internet = new[]
            {
                LinkStats.From(recent.Select(s => s.InternetAMs).ToArray()),
                LinkStats.From(recent.Select(s => s.InternetBMs).ToArray()),
            }
            // Bir adres iyiyse internet iyidir; tek sunucunun sorunu lag sayılmaz.
            .OrderBy(s => IsBad(s, internetLimitMs, 20)).ThenBy(s => s.LossRatio).ThenBy(s => s.MedianMs ?? double.MaxValue).First();

        Diagnosis Result(Verdict v, string text) => new(v, text, gateway, internet);

        if (recent.Length < MinSamples) return Result(Verdict.Measuring, "Ölçülüyor…");
        if (!IsBad(internet, internetLimitMs, 20)) return Result(Verdict.Good, "Bağlantı iyi");
        if (gateway.MedianMs is null) return Result(Verdict.BadUnknownSource, "Bağlantı kötü, kaynağı ayırt edilemiyor");

        var last = recent.TakeLast(TrafficSamples).ToArray();
        if (last.Average(s => s.DownMbps) > speedDownMbps * HeavyTraffic
            || last.Average(s => s.UpMbps) > speedUpMbps * HeavyTraffic)
            return Result(Verdict.BadTrafficHeavy, "Bir indirme ya da yükleme hattı dolduruyor olabilir");

        if (IsBad(gateway, 20, 10))
            return Result(Verdict.BadLocal, recent[^1].IsWireless
                ? "Sorun büyük ihtimalle Wi-Fi'da" : "Sorun büyük ihtimalle ev ağında");

        return Result(Verdict.BadProvider, "Sorun büyük ihtimalle sağlayıcıda ya da internet tarafında");
    }

    static bool IsBad(LinkStats s, double maxMs, double maxJitter)
        => s.MedianMs is null || s.MedianMs > maxMs || s.JitterMs > maxJitter || s.LossRatio >= MaxLoss;
}
