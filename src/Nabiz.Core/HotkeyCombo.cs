namespace Nabiz.Core;

public static class HotkeyCombo
{
    static readonly string[] Strong = ["Ctrl", "Alt", "Win"];

    /// <summary>Yalnızca Shift'li kısayollar her yerde büyük harf yazmayı engelleyeceği için geçersizdir.</summary>
    public static bool IsValid(string combo)
    {
        var parts = combo.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = parts[..^1];
        return parts[^1].Length > 0
            && modifiers.All(m => Strong.Append("Shift").Contains(m, StringComparer.OrdinalIgnoreCase))
            && modifiers.Any(m => Strong.Contains(m, StringComparer.OrdinalIgnoreCase));
    }
}
