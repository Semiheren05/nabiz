using System.Windows.Interop;

namespace Nabiz.App.Shell;

/// <summary>Tek kopya çalışmasını sağlar; ikinci açılış ilk kopyanın penceresini öne getirir.</summary>
sealed class SingleInstance : IDisposable
{
    const string MutexName = @"Local\Nabiz.TekKopya";
    public static readonly uint ExitMessage = Native.RegisterWindowMessage("Nabiz.Kapat");
    static readonly uint ShowMessage = Native.RegisterWindowMessage("Nabiz.PencereyiGoster");
    Mutex? mutex;
    HwndSource? receiver;

    public bool TryAcquire(TimeSpan wait, Action onSecondLaunch, Action onExitRequest)
    {
        if (!TakeMutex(wait))
        {
            Native.AllowSetForegroundWindow(-1);
            Native.PostMessage(Native.Broadcast, ShowMessage, 0, 0);
            return false;
        }

        receiver = new HwndSource(new HwndSourceParameters("Nabız alıcı") { WindowStyle = 0, Width = 0, Height = 0 });
        // Yönetici modundaysak normal izinli ikinci kopyanın mesajı da ulaşsın. Kapatma isteğine bu izin verilmez.
        Native.ChangeWindowMessageFilterEx(receiver.Handle, ShowMessage, 1, 0);
        receiver.AddHook((nint _, int msg, nint _, nint _, ref bool handled) =>
        {
            if ((uint)msg == ShowMessage) { onSecondLaunch(); handled = true; }
            else if ((uint)msg == ExitMessage) { handled = true; onExitRequest(); }
            return 0;
        });
        return true;
    }

    bool TakeMutex(TimeSpan wait)
    {
        try
        {
            mutex = new Mutex(false, MutexName);
            if (mutex.WaitOne(wait)) return true;
        }
        catch (AbandonedMutexException) { return true; }
        catch (UnauthorizedAccessException) { }
        mutex?.Dispose();
        mutex = null;
        return false;
    }

    /// <summary>Çalışan kopya kapanana kadar bekler.</summary>
    public static bool WaitUntilFree(TimeSpan wait)
    {
        try
        {
            if (!Mutex.TryOpenExisting(MutexName, out var running)) return true;
            using (running)
            {
                if (!running.WaitOne(wait)) return false;
                running.ReleaseMutex();
                return true;
            }
        }
        catch (AbandonedMutexException) { return true; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public void Dispose()
    {
        receiver?.Dispose();
        if (mutex is null) return;
        mutex.ReleaseMutex();
        mutex.Dispose();
        mutex = null;
    }
}
