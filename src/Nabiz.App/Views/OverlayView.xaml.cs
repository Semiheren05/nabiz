using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Nabiz.Core;

namespace Nabiz.App.Views;

/// <summary>Göstergenin içeriği. Oyunun üstünde ve Ayarlar'daki önizlemede aynısı kullanılır.</summary>
public partial class OverlayView : UserControl
{
    readonly Dictionary<string, Dial> dials = [];
    bool? rings;
    double scale;

    public OverlayView() => InitializeComponent();

    internal void Render(Snapshot data, GameSnapshot? game, AppSettings s)
    {
        Backdrop.Opacity = s.OverlayOpacity;
        ApplyShape(s.OverlayStyle != AppSettings.Plain, s.OverlayScale);
        Text.Inlines.Clear();
        if (rings == true) RenderRings(data, game, s);
        else foreach (var item in s.OverlayItems)
        {
            var parts = Parts(item, data, game, s).ToList();
            if (parts.Count == 0) continue;
            if (Text.Inlines.Count > 0) Add("   ", Ui.Brush("Muted"));
            foreach (var (text, brush) in parts) Add(text, brush);
        }
        if (Text.Inlines.Count == 0 && FpsBlock.Visibility != Visibility.Visible && dials.Count == 0) Add(s.OverlayItems is not ["fps"] ? "Ölçülüyor…" : s.FpsEnabled ? "Oyun bekleniyor" : "FPS ölçümü kapalı", Ui.Brush("Muted"));
        Line.Text = s.BottleneckLine ? game?.Bottleneck ?? "" : "";
        Line.Visibility = Line.Text == "" ? Visibility.Collapsed : Visibility.Visible;
    }

    void ApplyShape(bool useRings, double size)
    {
        if (rings == useRings && scale == size) return;
        scale = Scale.ScaleX = Scale.ScaleY = size;
        Frame.CornerRadius = new((useRings ? 34 : 6) * size);
        var (x, y) = useRings ? (18, 7) : (10, 5);
        Frame.Padding = new(x * size, y * size, x * size, y * size);
        if (rings == useRings) return;
        rings = useRings;
        Line.TextAlignment = useRings ? TextAlignment.Center : TextAlignment.Left;
        FpsBlock.Visibility = Visibility.Collapsed;
        Dials.Children.Clear();
        dials.Clear();
    }

    void RenderRings(Snapshot d, GameSnapshot? game, AppSettings s)
    {
        var fps = s.OverlayItems.Contains("fps") ? game?.Fps : null;
        FpsBlock.Visibility = fps is null ? Visibility.Collapsed : Visibility.Visible;
        if (fps is { } f) FpsText.Text = $"{f:0}";

        var h = d.Hardware;
        var wanted = s.OverlayItems.Where(i => i switch
        {
            "ping" => d.Ping is not null,
            "gpu" => h?.GpuTemp is not null || h?.GpuLoad is not null,
            "cpu" => h?.CpuTemp is not null || h?.CpuLoad is not null,
            "ram" => h is { RamUsedGb: not null, RamTotalGb: not null },
            _ => false,
        }).ToList();
        if (!wanted.SequenceEqual(dials.Keys))
        {
            Dials.Children.Clear();
            dials.Clear();
            foreach (var name in wanted)
            {
                var dial = new Dial { Kind = DialKind.Compact, Animated = false, Width = 54, Height = 54, Margin = new(5, 0, 5, 0) };
                dials[name] = dial;
                Dials.Children.Add(dial);
            }
        }
        foreach (var (name, dial) in dials) Fill(name, dial, d, s);
        if (s.OverlayItems.Contains("net"))
            foreach (var (text, brush) in Parts("net", d, game, s)) { if (dials.Count > 0) Add("   ", brush); Add(text, brush); }
    }

    static void Fill(string name, Dial dial, Snapshot d, AppSettings s)
    {
        void Chip(double? temp, double? load, string own, string label, Threshold limit)
        {
            if (temp is { } t) dial.Set(Gauge.Fraction(t, 100), Ui.OwnBrush(own, t, limit), $"{t:0}°", "", label, Ui.Brush(own));
            else dial.Set(Gauge.Fraction(load, 100), Ui.Brush(own), $"%{load:0}", "", label);
        }
        var h = d.Hardware;
        switch (name)
        {
            case "ping" when d.InternetMs is { } ms:
                dial.Set(Gauge.Ping(ms, s.Ping), Ui.OwnBrush("Net", ms, s.Ping), ms < 1 ? "<1" : $"{ms:0}", "", "ms", Ui.Brush("Net"));
                break;
            case "ping":
                dial.Set(1, Ui.Brush("Bad"), "yok", "", d.Ping is { AdapterConnected: false } ? "ağ" : "cevap", Ui.Brush("Bad"));
                break;
            case "gpu": Chip(h!.GpuTemp, h.GpuLoad, "Gpu", "GPU", s.GpuTemp); break;
            case "cpu": Chip(h!.CpuTemp, h.CpuLoad, "Cpu", "CPU", s.CpuTemp); break;
            case "ram": dial.Set(Gauge.Fraction(h!.RamUsedGb, h.RamTotalGb), Ui.Brush("Ink"), $"{h.RamUsedGb:0}", "", "GB", Ui.Brush("Muted")); break;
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
