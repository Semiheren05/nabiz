using System.Windows;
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
    nint handle;

    internal OverlayWindow(SettingsService settings)
    {
        this.settings = settings;
        InitializeComponent();
        View.Done.Click += OnDone;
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
        View.Render(data, game, settings.Current);
        // Bazı oyunlar öne geçer; göstergeyi yeniden en üste al.
        if (handle != 0) Native.SetWindowPos(handle, Native.TopMost, 0, 0, 0, 0, Native.SwpNoSize | Native.SwpNoMove | Native.SwpNoActivate);
    }

    public void BeginMove()
    {
        IsMoving = true;
        ApplyStyle();
        View.Done.Visibility = Visibility.Visible;
        View.Frame.BorderBrush = Ui.Brush("Good");
        Cursor = Cursors.SizeAll;
    }

    void OnDrag(object sender, MouseButtonEventArgs e) { if (IsMoving) DragMove(); }

    /// <summary>Taşırken tekerlek boyutu yüzde 5 değiştirir.</summary>
    void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (IsMoving) settings.Update(s => s with { OverlayScale = Math.Round(s.OverlayScale + 0.05 * Math.Sign(e.Delta), 2) });
    }

    void OnDone(object sender, RoutedEventArgs e)
    {
        if (Native.GetWindowRect(handle, out var r))
            settings.Update(s => s with { OverlayX = r.Left, OverlayY = r.Top });
        IsMoving = false;
        View.Done.Visibility = Visibility.Collapsed;
        View.Frame.BorderBrush = Brushes.Transparent;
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
