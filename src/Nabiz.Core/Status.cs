namespace Nabiz.Core;

/// <summary>Ana ekranın en üstündeki tek cümlelik durum.</summary>
public sealed record Status(string Headline, string Detail, Level Level)
{
    const double Full = 0.95;

    /// <summary>En önemli sorun tek başına yazılır: sıcaklık, bağlantı, dolan bellek.</summary>
    public static Status Of(Diagnosis d, HardwareReading? h, AppSettings s, LagEvent? lastLag)
    {
        var detail = lastLag is null ? "Nabız açıldığından beri lag olmadı" : $"Son lag {lastLag.Time:HH.mm}: {lastLag.Text}";
        Status Say(string text, Level level) => new(text, detail, level);

        if (h?.GpuTemp >= s.GpuTemp.Red) return Say("Ekran kartı çok sıcak", Level.Red);
        if (h?.CpuTemp >= s.CpuTemp.Red) return Say("İşlemci çok sıcak", Level.Red);
        if (d.IsBad || d.Verdict == Verdict.NoNetwork) return Say(d.Text, Level.Red);
        if (h?.GpuMemUsedMb >= Full * h?.GpuMemTotalMb) return Say("Ekran kartı belleği dolmak üzere", Level.Yellow);
        if (h?.RamUsedGb >= Full * h?.RamTotalGb) return Say("RAM dolmak üzere", Level.Yellow);
        return Say(d.Verdict == Verdict.Measuring ? d.Text : "Her şey yolunda", Level.Normal);
    }
}

/// <summary>Değerleri kadrandaki 0-1 aralığına çevirir.</summary>
public static class Gauge
{
    /// <summary>Kırmızı sınır, gecikme kadranının bu noktasındadır.</summary>
    public const double PingRedAt = 0.8;

    public static double Fraction(double? value, double? max) => value is { } v && max > 0 ? Math.Clamp(v / max.Value, 0, 1) : 0;
    public static double Ping(double? ms, Threshold limit) => Fraction(ms, limit.Red / PingRedAt);
}
