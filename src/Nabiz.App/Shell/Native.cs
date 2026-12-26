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
}
