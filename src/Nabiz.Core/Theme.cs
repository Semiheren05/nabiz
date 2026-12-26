namespace Nabiz.Core;

/// <summary>Bir renk teması. Net, Gpu ve Cpu ölçümlerin kendi renkleridir; Warn ve Bad uyarı içindir.</summary>
public sealed record Theme(string Key, string Name, bool Light, string Back, string Panel, string Track, string Ink, string Muted,
    string Net, string Gpu, string Cpu, string Warn, string Bad)
{
    public const string Default = "gece";

    public static readonly IReadOnlyList<Theme> All =
    [
        new(Default, "Gece", false, "#13232B", "#1B3039", "#24404B", "#EAF4F2", "#8FAAB0", "#5FE0B0", "#FFB454", "#7DB8FF", "#F5DC4B", "#FF6B70"),
        new("kor", "Kor", false, "#241817", "#33211F", "#4A302C", "#FBEDE6", "#C0A298", "#F6B79B", "#E59ACB", "#B9B2F5", "#F5DC4B", "#FF5F64"),
        new("mor", "Derin mor", false, "#1C1830", "#28223F", "#3A3260", "#F0ECFF", "#A9A1CD", "#6FE3E1", "#FF9BD2", "#A79BFF", "#F5DC4B", "#FF6B70"),
        new("siyah", "Siyah", false, "#000000", "#141414", "#2B2B2B", "#FFFFFF", "#A0A0A0", "#4DF0A0", "#FFA63D", "#5CB0FF", "#F5DC4B", "#FF5C62"),
        new("gunduz", "Gündüz", true, "#EDF3F4", "#DCE7E9", "#C3D3D7", "#15282F", "#48606A", "#08704F", "#A34E00", "#1F5DB5", "#7A6300", "#C1202E"),
    ];

    public static Theme Of(string? key) => All.FirstOrDefault(t => t.Key == key) ?? All[0];
}
