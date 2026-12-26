using System.Diagnostics;

namespace Nabiz.App.Shell;

/// <summary>Kurulum programı açık Nabız'ı bununla kapatır. Pencereyi kapatmak programı yalnızca gizlerdi.</summary>
static class ExitSignal
{
    public const string Argument = "--kapat";

    /// <returns>Kapandıysa ya da zaten kapalıysa true.</returns>
    public static bool Send(TimeSpan wait)
    {
        Native.PostMessage(Native.Broadcast, SingleInstance.ExitMessage, 0, 0);
        var clock = Stopwatch.StartNew();
        if (!SingleInstance.WaitUntilFree(wait)) return false;
        // Kilit bırakıldıktan sonra da süreç kısa süre yaşar ve dosyası kilitli kalır.
        while (OthersRunning())
        {
            if (clock.Elapsed > wait) return false;
            Thread.Sleep(100);
        }
        return true;
    }

    static bool OthersRunning()
    {
        using var me = Process.GetCurrentProcess();
        var found = false;
        foreach (var p in Process.GetProcessesByName(me.ProcessName))
            using (p) found |= p.Id != me.Id && p.SessionId == me.SessionId;
        return found;
    }
}
