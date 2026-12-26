using System.Runtime.InteropServices;

namespace Nabiz.App.Shell;

static class Native
{
    public const int GwlExStyle = -20;
    public const int ExTransparent = 0x20, ExToolWindow = 0x80, ExNoActivate = 0x08000000;
    public const uint SwpNoSize = 1, SwpNoMove = 2, SwpNoActivate = 0x10;
    public static readonly nint TopMost = -1, Broadcast = 0xFFFF;

    public readonly record struct Rect(int Left, int Top, int Right, int Bottom);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern bool PostMessage(nint hwnd, uint message, nint w, nint l);
    [DllImport("user32.dll")] public static extern bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint info);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    // ---- Ekranın yenileme hızı ----
    [DllImport("user32.dll")] static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(nint dc, int index);

    /// <summary>Ana ekranın saniyedeki yenileme sayısı; okunamazsa 144.</summary>
    public static int RefreshRate()
    {
        var dc = GetDC(0);
        if (dc == 0) return 144;
        var hz = GetDeviceCaps(dc, 116);
        ReleaseDC(0, dc);
        return hz > 1 ? hz : 144;
    }

    // ---- Öndeki pencere ----
    public const int GwlStyle = -16;
    public const int Caption = 0x00C00000;

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern nint GetShellWindow();
    [DllImport("advapi32.dll", SetLastError = true)] public static extern bool OpenProcessToken(nint process, uint access, out Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint hwnd, out int processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(nint hwnd, [Out] char[] text, int size);
    [DllImport("user32.dll")] public static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] public static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern nint OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool QueryFullProcessImageName(nint process, uint flags, [Out] char[] name, ref int size);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(nint handle);

    // ---- Bizimle birlikte kapanan alt süreç ----
    [StructLayout(LayoutKind.Sequential)]
    public struct JobLimits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public nuint MinWorkingSet, MaxWorkingSet;
        public uint ActiveProcesses;
        public nuint Affinity;
        public uint Priority, Scheduling;
        public ulong Io1, Io2, Io3, Io4, Io5, Io6;
        public nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint CreateJobObject(nint security, string? name);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetInformationJobObject(nint job, int kind, ref JobLimits limits, int size);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool AssignProcessToJobObject(nint job, nint process);

    // ---- Oturumun sahibi ----
    [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)]
    public static extern bool WTSQuerySessionInformation(nint server, int session, int kind, out nint buffer, out int bytes);
    [DllImport("wtsapi32.dll")] public static extern void WTSFreeMemory(nint buffer);

    // ---- Yerel grup üyeliği ----
    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] public static extern int NetLocalGroupAddMembers(string? server, string group, int level, ref nint sid, int count);
    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] public static extern int NetLocalGroupDelMembers(string? server, string group, int level, ref nint sid, int count);
    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
    public static extern int NetLocalGroupGetMembers(string? server, string group, int level, out nint buffer, int preferred, out int read, out int total, nint resume);
    [DllImport("netapi32.dll")] public static extern int NetApiBufferFree(nint buffer);
}
