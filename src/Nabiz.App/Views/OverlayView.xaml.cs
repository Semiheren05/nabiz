using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Nabiz.Core;

namespace Nabiz.App.Views;

/// <summary>Göstergenin içeriği. Oyunun üstünde ve Ayarlar'daki önizlemede aynısı kullanılır.</summary>
public partial class OverlayView : UserControl
{
    /// <summary>Halka ya da çubuk olarak gösterilebilen bir değer. Color sınır aşılınca değişir, Own değişmez.</summary>
    sealed record Meter(double Fraction, Brush Color, string Text, string Unit, string Name, string Value, Brush Own);
    sealed record CardRow(TextBlock Name, Border Bar, TextBlock Value);

    const double BarWidth = 88;
    readonly Dictionary<string, Dial> dials = [];
    readonly List<CardRow> rows = [];
    string? shape;
    double scale;

    public OverlayView() => InitializeComponent();

    internal void Render(Snapshot data, GameSnapshot? game, AppSettings s)
    {
        Backdrop.Color = ((SolidColorBrush)Ui.Brush("Back")).Color;
        Backdrop.Opacity = s.OverlayOpacity;
        ApplyShape(s.OverlayStyle, s.OverlayScale);
        Text.Inlines.Clear();
        var fps = s.OverlayItems.Contains("fps") ? game?.Fps : null;
        var meters = s.OverlayItems.Select(i => (Item: i, Meter: Read(i, data, s))).Where(x => x.Meter is not null).ToDictionary(x => x.Item, x => x.Meter!);
        switch (shape)
        {
            case AppSettings.Single: RenderSingle(fps, meters.Values); break;
            case AppSettings.Card: RenderCard(fps, meters.Values, data, s); break;
            case AppSettings.Plain:
                foreach (var item in s.OverlayItems)
                {
                    var parts = Parts(item, data, game, s).ToList();
                    if (parts.Count == 0) continue;
                    if (Text.Inlines.Count > 0) Add("   ", Ui.Brush("Muted"));
                    foreach (var (text, brush) in parts) Add(text, brush);
                }
                if (Text.Inlines.Count == 0) Add(Waiting(s), Ui.Brush("Muted"));
                break;
            default:
                RenderRings(fps, meters, data, s);
                if (Text.Inlines.Count == 0 && fps is null && meters.Count == 0) Add(Waiting(s), Ui.Brush("Muted"));
                break;
        }
        // Tek kadranda yazıya yer yok.
        Line.Text = s.BottleneckLine && shape != AppSettings.Single ? game?.Bottleneck ?? "" : "";
        Line.Visibility = Line.Text == "" ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Tek kadranda halkaların adı yazmaz; Ayarlar bu sırayı gösterir.</summary>
    internal static string? RingOrder(Snapshot d, AppSettings s)
        => s.OverlayStyle != AppSettings.Single ? null : string.Join(", ", s.OverlayItems.Select(i => Read(i, d, s)?.Name).OfType<string>());

    static string Waiting(AppSettings s) => s.OverlayItems is not ["fps"] ? "Ölçülüyor…" : s.FpsEnabled ? "Oyun bekleniyor" : "FPS ölçümü kapalı";

    void ApplyShape(string style, double size)
    {
        if (shape == style && scale == size) return;
        scale = Scale.ScaleX = Scale.ScaleY = size;
        var (corner, x, y) = style switch { AppSettings.Single => (72, 6, 6), AppSettings.Card => (14, 16, 11), AppSettings.Plain => (6, 10, 5), _ => (34, 18, 7) };
        Frame.CornerRadius = new(corner * size);
        Frame.Padding = new(x * size, y * size, x * size, y * size);
        if (shape == style) return;
        shape = style;
        static Visibility Shown(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;
        Whole.Visibility = Shown(style == AppSettings.Single);
        CardPanel.Visibility = Shown(style == AppSettings.Card);
        Strip.Visibility = Shown(style is AppSettings.Rings or AppSettings.Plain);
        Line.TextAlignment = style == AppSettings.Rings ? TextAlignment.Center : TextAlignment.Left;
        Line.MaxWidth = style == AppSettings.Card ? CardPanel.Width : double.PositiveInfinity;
        FpsBlock.Visibility = Visibility.Collapsed;
        Dials.Children.Clear();
        dials.Clear();
    }

    void RenderRings(double? fps, Dictionary<string, Meter> meters, Snapshot d, AppSettings s)
    {
        FpsBlock.Visibility = fps is null ? Visibility.Collapsed : Visibility.Visible;
        if (fps is { } f) FpsText.Text = $"{f:0}";
        if (!meters.Keys.SequenceEqual(dials.Keys))
        {
            Dials.Children.Clear();
            dials.Clear();
            foreach (var name in meters.Keys)
            {
                var dial = new Dial { Kind = DialKind.Compact, Animated = false, Width = 54, Height = 54, Margin = new(5, 0, 5, 0) };
                dials[name] = dial;
                Dials.Children.Add(dial);
            }
        }
        foreach (var (name, m) in meters) dials[name].Set(m.Fraction, m.Color, m.Text, "", m.Unit, m.Own);
        if (s.OverlayItems.Contains("net"))
            foreach (var (text, brush) in Parts("net", d, null, s)) { if (dials.Count > 0) Add("   ", brush); Add(text, brush); }
    }

    /// <summary>Oyun yokken ortada FPS yerine ilk değer durur.</summary>
    void RenderSingle(double? fps, IReadOnlyCollection<Meter> meters)
    {
        var (text, caption) = fps is { } f ? ($"{f:0}", "FPS") : meters.FirstOrDefault() is { } first ? (first.Text, first.Unit) : ("–", "");
        Whole.Set([.. meters.Select(m => (m.Fraction, m.Color))], text, caption);
    }

    void RenderCard(double? fps, IReadOnlyCollection<Meter> meters, Snapshot d, AppSettings s)
    {
        CardFps.Visibility = fps is null ? Visibility.Collapsed : Visibility.Visible;
        if (fps is { } f) CardFpsText.Text = $"{f:0}";
        while (rows.Count < meters.Count) AddRow();
        while (rows.Count > meters.Count) { rows.RemoveAt(rows.Count - 1); Rows.Children.RemoveAt(rows.Count); }
        foreach (var (row, m) in rows.Zip(meters))
        {
            (row.Name.Text, row.Name.Foreground) = (m.Name, m.Own);
            (row.Bar.Width, row.Bar.Background) = (BarWidth * m.Fraction, m.Color);
            (row.Value.Text, row.Value.Foreground) = (m.Value, m.Color == Ui.Brush("Warn") || m.Color == Ui.Brush("Bad") ? m.Color : Ui.Brush("Ink"));
        }
        var net = s.OverlayItems.Contains("net") ? string.Concat(Parts("net", d, null, s).Select(p => p.Item1)) : "";
        CardText.Text = net != "" ? net : fps is null && meters.Count == 0 ? Waiting(s) : "";
        CardText.Visibility = CardText.Text == "" ? Visibility.Collapsed : Visibility.Visible;
    }

    void AddRow()
    {
        var name = new TextBlock { FontSize = 13, Width = 40, VerticalAlignment = VerticalAlignment.Center };
        var bar = new Border { CornerRadius = new(2.5), Height = 5, HorizontalAlignment = HorizontalAlignment.Left };
        var track = new Border { CornerRadius = new(2.5), Height = 5, Width = BarWidth, Child = bar, VerticalAlignment = VerticalAlignment.Center };
        track.SetResourceReference(Border.BackgroundProperty, "Track");
        var value = new TextBlock { FontSize = 15, Width = 64, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        rows.Add(new(name, bar, value));
        Rows.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 2, 0, 2), Children = { name, track, value } });
    }

    static Meter? Read(string item, Snapshot d, AppSettings s)
    {
        Meter? Chip(double? temp, double? load, string own, string name, Threshold limit)
            => temp is { } t ? new(Gauge.Fraction(t, 100), Ui.OwnBrush(own, t, limit), $"{t:0}°", name, name, $"{t:0}°", Ui.Brush(own))
            : load is { } l ? new(Gauge.Fraction(l, 100), Ui.Brush(own), $"%{l:0}", name, name, $"%{l:0}", Ui.Brush(own)) : null;
        var h = d.Hardware;
        switch (item)
        {
            case "ping" when d.InternetMs is { } ms:
                return new(Gauge.Ping(ms, s.Ping), Ui.OwnBrush("Net", ms, s.Ping), ms < 1 ? "<1" : $"{ms:0}", "ms", "Ping", Ui.Ms(ms), Ui.Brush("Net"));
            case "ping" when d.Ping is { } p:
                var what = p.AdapterConnected ? "cevap" : "ağ";
                return new(1, Ui.Brush("Bad"), "yok", what, "Ping", $"{what} yok", Ui.Brush("Bad"));
            case "gpu": return Chip(h?.GpuTemp, h?.GpuLoad, "Gpu", "GPU", s.GpuTemp);
            case "cpu": return Chip(h?.CpuTemp, h?.CpuLoad, "Cpu", "CPU", s.CpuTemp);
            case "ram" when h is { RamUsedGb: { } used, RamTotalGb: { } all }:
                return new(Gauge.Fraction(used, all), Ui.Brush("Ink"), $"{used:0}", "GB", "RAM", $"{used:0} GB", Ui.Brush("Muted"));
            default: return null;
        }
    }

    void Add(string text, Brush brush) => Text.Inlines.Add(new Run(text) { Foreground = brush });

    static IEnumerable<(string, Brush)> Parts(string item, Snapshot d, GameSnapshot? game, AppSettings s)
    {
        var (ink, muted, h) = (Ui.Brush("Ink"), Ui.Brush("Muted"), d.Hardware);
        switch (item)
        {
            case "fps" when game?.Fps is { } fps:
                yield return ($"{fps:0} FPS", ink);
                break;
            case "ping":
                if (d.InternetMs is { } ms) yield return (Ui.Ms(ms), Ui.LevelBrush(ms, s.Ping));
                else if (d.Ping is { AdapterConnected: false }) yield return ("ağ yok", Ui.Brush("Bad"));
                else if (d.Ping is not null) yield return ("cevap yok", Ui.Brush("Warn"));
                break;
            case "cpu" when h?.CpuTemp is not null || h?.CpuLoad is not null:
                yield return ("CPU", muted);
                if (h.CpuTemp is { } ct) yield return ($" {ct:0}°", Ui.LevelBrush(ct, s.CpuTemp));
                if (h.CpuLoad is { } cl) yield return ($" {cl:0}%", ink);
                break;
            case "gpu" when h?.GpuTemp is not null || h?.GpuLoad is not null:
                yield return ("GPU", muted);
                if (h.GpuTemp is { } gt) yield return ($" {gt:0}°", Ui.LevelBrush(gt, s.GpuTemp));
                if (h.GpuLoad is { } gl) yield return ($" {gl:0}%", ink);
                break;
            case "ram" when h?.RamUsedGb is { } ram:
                yield return ("RAM", muted);
                yield return ($" {ram:0.0} GB", ink);
                break;
            case "net" when d is { DownMbps: { } down, UpMbps: { } up }:
                yield return ($"↓ {Ui.Speed(down)}  ↑ {Ui.Speed(up)}", ink);
                break;
        }
    }
}
