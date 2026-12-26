using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Nabiz.App.Shell;
using Nabiz.Core.Games;

namespace Nabiz.App.Readers;

/// <summary>Öndeki pencerenin programını ve ekranı kaplayıp kaplamadığını okur.</summary>
sealed class ForegroundReader
{
    (int Pid, string Exe, string? Description)? cached;

    public ForegroundApp? Read()
    {
        var window = Native.GetForegroundWindow();
        if (window == 0 || Native.GetWindowThreadProcessId(window, out var pid) == 0 || pid == 0) return null;
        if (cached?.Pid != pid)
        {
            if (ProcessSnapshot.NameOf(pid) is not { } name) return null;
            // Hile korumalı oyuna ve korumanın kendisine hiç erişilmez; adı pencere başlığından gelir.
            var path = AntiCheat.IsGuard(name) || AntiCheat.IsProtected(name) ? null : PathOf(pid);
            cached = (pid, name, path is null ? null : Describe(path));
        }
        var title = new char[256];
        var length = Native.GetWindowText(window, title, title.Length);
        return new(pid, cached.Value.Exe, cached.Value.Description, new string(title, 0, length), CoversScreen(window));
    }

    static bool CoversScreen(nint window)
    {
        // Başlık çubuğu olan pencere, görev çubuğu gizliyken ekranı kaplasa da tam ekran değildir.
        if ((Native.GetWindowLongPtr(window, Native.GwlStyle) & Native.Caption) == Native.Caption) return false;
        var info = new Native.MonitorInfo { Size = Marshal.SizeOf<Native.MonitorInfo>() };
        if (!Native.GetWindowRect(window, out var r) || !Native.GetMonitorInfo(Native.MonitorFromWindow(window, 2), ref info)) return false;
        var m = info.Monitor;
        return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
    }

    static string? PathOf(int pid)
    {
        const uint limitedQuery = 0x1000;
        var process = Native.OpenProcess(limitedQuery, false, pid);
        if (process == 0) return null;
        try
        {
            var name = new char[1024];
            var size = name.Length;
            return Native.QueryFullProcessImageName(process, 0, name, ref size) ? new string(name, 0, size) : null;
        }
        finally { Native.CloseHandle(process); }
    }

    static string? Describe(string path)
    {
        try { return FileVersionInfo.GetVersionInfo(path).FileDescription; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }
}
