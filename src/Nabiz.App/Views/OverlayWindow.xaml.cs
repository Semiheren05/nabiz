using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Nabiz.App.Shell;
using Nabiz.Core;
using Forms = System.Windows.Forms;

namespace Nabiz.App.Views;

/// <summary>Oyunun üstünde duran, tıklamaları geçiren küçük gösterge. Konumlar fiziksel pikseldir.</summary>
public partial class OverlayWindow : Window
{
    readonly SettingsService settings;
    readonly Dictionary<string, Dial> dials = [];
    nint handle;
    bool? rings;

    internal OverlayWindow(SettingsService settings)
    {
        this.settings = settings;
        InitializeComponent();
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        ContentRendered += (_, _) => Place();
        // FPS görününce ya da biçim değişince boyut değişir; kenardan taşmasın.
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(Place);
    }

    public bool IsMoving { get; private set; }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        handle = new WindowInteropHelper(this).Handle;
        ApplyStyle();
    }

    void ApplyStyle()
    {
        var style = Native.GetWindowLongPtr(handle, Native.GwlExStyle) | Native.ExToolWindow | Native.ExNoActivate;
        style = IsMoving ? style & ~Native.ExTransparent : style | Native.ExTransparent;
        Native.SetWindowLongPtr(handle, Native.GwlExStyle, style);
    }

    void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Place);

    void Place()
    {
        if (handle == 0 || IsMoving || !Native.GetWindowRect(handle, out var r)) return;
        static Box ToBox(System.Drawing.Rectangle b) => new(b.X, b.Y, b.Width, b.Height);
        var primary = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        var s = settings.Current;
        Box[] screens = [.. Forms.Screen.AllScreens.Select(sc => ToBox(sc.Bounds))];
        double w = r.Right - r.Left, h = r.Bottom - r.Top;
        var (x, y) = OverlayPlacement.Resolve(s.OverlayX, s.OverlayY, w, h, screens, ToBox(primary.Bounds));
        (x, y) = OverlayPlacement.KeepInside(x, y, w, h, screens);
        Native.SetWindowPos(handle, Native.TopMost, (int)x, (int)y, 0, 0, Native.SwpNoSize | Native.SwpNoActivate);
    }

    internal void Render(Snapshot data, GameSnapshot? game)
    {
        var s = settings.Current;
        Backdrop.Opacity = s.OverlayOpacity;
        ApplyShape(s.OverlayStyle != AppSettings.Plain);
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
        // Bazı oyunlar öne geçer; göstergeyi yeniden en üste al.
        if (handle != 0) Native.SetWindowPos(handle, Native.TopMost, 0, 0, 0, 0, Native.SwpNoSize | Native.SwpNoMove | Native.SwpNoActivate);
    }

    void ApplyShape(bool useRings)
    {
        if (rings == useRings) return;
        rings = useRings;
        Frame.CornerRadius = new(useRings ? 34 : 6);
        Frame.Padding = useRings ? new(18, 7, 18, 7) : new(10, 5, 10, 5);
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
                dial.Set(1, Ui.Brush("Bad"), "yok", "", "ağ", Ui.Brush("Bad"));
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

    public void BeginMove()
    {
        IsMoving = true;
        ApplyStyle();
        Done.Visibility = Visibility.Visible;
        Frame.BorderBrush = Ui.Brush("Good");
        Cursor = Cursors.SizeAll;
    }

    void OnDrag(object sender, MouseButtonEventArgs e) { if (IsMoving) DragMove(); }

    void OnDone(object sender, RoutedEventArgs e)
    {
        if (Native.GetWindowRect(handle, out var r))
            settings.Update(s => s with { OverlayX = r.Left, OverlayY = r.Top });
        IsMoving = false;
        Done.Visibility = Visibility.Collapsed;
        Frame.BorderBrush = Brushes.Transparent;
        Cursor = null;
        ApplyStyle();
        Place();
    }

    protected override void OnClosed(EventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        base.OnClosed(e);
    }
}
