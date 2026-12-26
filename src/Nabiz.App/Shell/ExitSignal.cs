using System.Diagnostics;

namespace Nabiz.App.Shell;

/// <summary>Kurulum programı açık Nabız'ı bununla kapatır. Pencereyi kapatmak programı yalnızca gizlerdi.</summary>
static class ExitSignal
{
    public const string Argument = "--kapat";

    /// <summary>Kurulum programı bu kodlara göre ne söyleyeceğine karar verir.</summary>
    public const int Closed = 0, StillOpen = 1, OtherUser = 3;

    public static int Send(TimeSpan wait)
    {
        // Başka bir Windows oturumundaki kopyaya mesaj ulaşmaz, ama dosyayı o da kilitler.
        if (Running(otherSessions: true)) return OtherUser;
        Native.PostMessage(Native.Broadcast, SingleInstance.ExitMessage, 0, 0);
        var clock = Stopwatch.StartNew();
        if (!SingleInstance.WaitUntilFree(wait)) return StillOpen;
        // Kilit bırakıldıktan sonra da süreç kısa süre yaşar ve dosyası kilitli kalır.
        while (Running(otherSessions: false))
        {
            if (clock.Elapsed > wait) return StillOpen;
            Thread.Sleep(100);
        }
        return Closed;
    }

    static bool Running(bool otherSessions)
    {
        using var me = Process.GetCurrentProcess();
        var found = false;
        foreach (var p in Process.GetProcessesByName(me.ProcessName))
            using (p) found |= p.Id != me.Id && p.SessionId != me.SessionId == otherSessions;
        return found;
    }
}
