using System.Windows.Input;
using System.Windows.Interop;

namespace Nabiz.App.Shell;

/// <summary>Oyundayken de çalışan genel klavye kısayolu.</summary>
sealed class Hotkey : IDisposable
{
    const int Id = 1, WmHotkey = 0x0312;
    const uint NoRepeat = 0x4000;
    static readonly nint MessageOnly = -3;
    readonly HwndSource window = new(new HwndSourceParameters("Nabız kısayol") { ParentWindow = MessageOnly });
    Action? pressed;

    public Hotkey() => window.AddHook((nint _, int msg, nint _, nint _, ref bool handled) =>
    {
        if (msg == WmHotkey) { pressed?.Invoke(); handled = true; }
        return 0;
    });

    /// <summary>Örnek: "Ctrl+Shift+M". Geçersizse ya da başka program kullanıyorsa false döner.</summary>
    public bool TryRegister(string combo, Action onPressed)
    {
        Native.UnregisterHotKey(window.Handle, Id);
        pressed = onPressed;
        return TryParse(combo, out var modifiers, out var key)
            && Native.RegisterHotKey(window.Handle, Id, (uint)modifiers | NoRepeat, (uint)KeyInterop.VirtualKeyFromKey(key));
    }

    static bool TryParse(string combo, out ModifierKeys modifiers, out Key key)
    {
        modifiers = ModifierKeys.None;
        key = Key.None;
        var parts = combo.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts.SkipLast(1))
        {
            ModifierKeys? m = part.ToUpperInvariant() switch
            {
                "CTRL" => ModifierKeys.Control, "SHIFT" => ModifierKeys.Shift,
                "ALT" => ModifierKeys.Alt, "WIN" => ModifierKeys.Windows, _ => null,
            };
            if (m is null) return false;
            modifiers |= m.Value;
        }
        return modifiers != ModifierKeys.None && Enum.TryParse(parts[^1], true, out key) && key != Key.None;
    }

    /// <summary>Basılan tuşlardan kısayol metni üretir; yalnızca Ctrl/Shift gibi tuşlar basılıysa null.</summary>
    public static string? Describe(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var m = Keyboard.Modifiers;
        if (m == ModifierKeys.None || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return null;
        var parts = new List<string>();
        if (m.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (m.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (m.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (m.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        return string.Join('+', [.. parts, key.ToString()]);
    }

    public void Dispose()
    {
        Native.UnregisterHotKey(window.Handle, Id);
        window.Dispose();
    }
}
