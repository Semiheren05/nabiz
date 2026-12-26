using System.Windows;
using System.Windows.Media;
using Nabiz.Core;

namespace Nabiz.App.Views;

/// <summary>Seçilen temayı uygulamanın kaynaklarına yazar. Renk anahtarları: Back, Panel, Track, Ink, Muted, Net, Gpu, Cpu, Good, Warn, Bad.</summary>
static class ThemeResources
{
    static readonly object[] AccentColors = [SystemColors.AccentColorKey, SystemColors.AccentColorLight1Key, SystemColors.AccentColorLight2Key, SystemColors.AccentColorLight3Key,
        SystemColors.AccentColorDark1Key, SystemColors.AccentColorDark2Key, SystemColors.AccentColorDark3Key];
    static readonly object[] AccentBrushes = [SystemColors.AccentColorBrushKey, SystemColors.AccentColorLight1BrushKey, SystemColors.AccentColorLight2BrushKey, SystemColors.AccentColorLight3BrushKey,
        SystemColors.AccentColorDark1BrushKey, SystemColors.AccentColorDark2BrushKey, SystemColors.AccentColorDark3BrushKey];

    public static Theme? Current { get; private set; }

    /// <returns>Tema değiştiyse true.</returns>
    public static bool Apply(string key)
    {
        var t = Theme.Of(key);
        if (t == Current) return false;
        var r = Application.Current.Resources;
        foreach (var (name, hex) in new[] { ("Back", t.Back), ("Panel", t.Panel), ("Track", t.Track), ("Ink", t.Ink), ("Muted", t.Muted),
            ("Net", t.Net), ("Gpu", t.Gpu), ("Cpu", t.Cpu), ("Good", t.Net), ("Warn", t.Warn), ("Bad", t.Bad) }) r[name] = BrushOf(hex);
        // Fluent denetimleri Windows vurgu rengi yerine temanınkini kullansın.
        var accent = BrushOf(t.Net);
        foreach (var k in AccentColors) r[k] = accent.Color;
        foreach (var k in AccentBrushes) r[k] = accent;
        // Fluent vurgu rengini yüklenirken okur; bu yüzden renklerden sonra ve her değişiklikte yeniden yüklenir.
        r.MergedDictionaries.Clear();
        r.MergedDictionaries.Add(new() { Source = new($"pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.{(t.Light ? "Light" : "Dark")}.xaml") });
        Current = t;
        return true;
    }

    public static SolidColorBrush BrushOf(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    /// <summary>Rengini kendi çizen parçalar kaynak değişikliğini fark etmez; görünmeyen sekmedekiler dahil yeniden çizilir.</summary>
    public static void Redraw(DependencyObject root)
    {
        if (root is Dial or SegmentDial or MultiDial or LagStrip) ((UIElement)root).InvalidateVisual();
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) Redraw(child);
    }
}
