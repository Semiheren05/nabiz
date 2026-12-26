using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Nabiz.App.Views;

enum DialKind { Large, Center, Compact, Ring }

/// <summary>
/// Halkalı gösterge. Large: iki halka ve yazılar. Center: çentikli büyük kadran ve nabız çizgisi.
/// Compact: oyun göstergesi. Ring: yalnızca tam halka. Çizim 200x200'lük alanda yapılıp ölçeklenir.
/// </summary>
sealed class Dial : FrameworkElement
{
    internal const double Size = 200, Start = 135, Sweep = 270;
    const double Middle = 100;
    static readonly Duration Glide = new(TimeSpan.FromMilliseconds(450));
    static readonly IEasingFunction Ease = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });

    static DependencyProperty Register(string name, Type type, object? value)
        => DependencyProperty.Register(name, type, typeof(Dial), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    static readonly DependencyProperty OuterProperty = Register("Outer", typeof(double), 0.0);
    static readonly DependencyProperty InnerProperty = Register("Inner", typeof(double), 0.0);

    double outer, inner;
    bool intro;
    bool hasInner;
    string text = "", caption = "", label = "";
    Brush color = Brushes.White, labelColor = Brushes.White;
    IReadOnlyList<double> pulse = [];

    public DialKind Kind { get; set; }
    /// <summary>Oyun göstergesinde kapalıdır: her saniye canlandırmak ekran kartını boşuna yorar.</summary>
    public bool Animated { get; set; } = true;
    /// <summary>Bu orandan sonraki çentikler kırmızıdır.</summary>
    public double RedFrom { get; set; } = 1.1;

    public void Set(double value, Brush brush, string text = "", string caption = "", string label = "", Brush? labelBrush = null,
        double? innerValue = null, IReadOnlyList<double>? pulse = null)
    {
        var same = this.text == text && this.caption == caption && this.label == label && color == brush && labelColor == (labelBrush ?? brush)
            && hasInner == innerValue.HasValue && pulse is null;
        (this.text, this.caption, this.label, color, labelColor, hasInner) = (text, caption, label, brush, labelBrush ?? brush, innerValue.HasValue);
        this.pulse = pulse ?? [];
        Move(OuterProperty, ref outer, value);
        Move(InnerProperty, ref inner, innerValue ?? 0);
        if (same) return;
        AutomationProperties.SetName(this, string.Join(" ", new[] { label, text, caption }.Where(s => s != "")));
        InvalidateVisual();
    }

    void Move(DependencyProperty property, ref double target, double value)
    {
        if (Math.Abs(value - target) < 0.002) return;
        target = value;
        if (intro) return; // açılış hareketi bitince yeni değere kayılır
        if (Animated && IsVisible && SystemParameters.ClientAreaAnimation)
        {
            var glide = new DoubleAnimation(value, Glide) { EasingFunction = Ease };
            // 165 Hz ekranda her karede çizmek gereksiz yük olur.
            Timeline.SetDesiredFrameRate(glide, 30);
            BeginAnimation(property, glide);
        }
        else
        {
            BeginAnimation(property, null);
            SetValue(property, value);
        }
    }

    /// <summary>Açılışta halkalar bir kez sonuna kadar dolar, sonra gerçek değere iner.</summary>
    public void PlayIntro()
    {
        if (intro || !Animated || !IsVisible || !SystemParameters.ClientAreaAnimation) return;
        intro = true;
        DoubleAnimation To(double value) => new(value, new Duration(TimeSpan.FromMilliseconds(750))) { EasingFunction = Ease };
        void Play(DependencyProperty property, double value, Action? done = null)
        {
            var move = To(value);
            Timeline.SetDesiredFrameRate(move, 30);
            if (done is not null) move.Completed += (_, _) => done();
            BeginAnimation(property, move);
        }
        if (hasInner) Play(InnerProperty, 1);
        Play(OuterProperty, 1, () =>
        {
            intro = false;
            Play(OuterProperty, outer);
            Play(InnerProperty, inner);
        });
    }

    protected override Size MeasureOverride(Size available)
    {
        var side = Math.Min(available.Width, available.Height);
        if (!double.IsFinite(side)) side = Size;
        return new(side, side);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var side = Math.Min(ActualWidth, ActualHeight);
        if (side <= 0) return;
        dc.PushTransform(new ScaleTransform(side / Size, side / Size));
        dc.DrawEllipse(Brushes.Transparent, null, new(Middle, Middle), Middle, Middle); // bütün alan tıklanabilsin
        var (value, ink, muted) = ((double)GetValue(OuterProperty), Ui.Brush("Ink"), Ui.Brush("Muted"));
        switch (Kind)
        {
            case DialKind.Ring:
                Arc(dc, 82, 23, -90, 360, value, color);
                break;
            case DialKind.Compact:
                Arc(dc, 86, 17, Start, Sweep, value, color);
                Write(dc, text, 66, ink, 97, 132);
                Write(dc, label, 36, labelColor, 178, 90);
                break;
            case DialKind.Large:
                Arc(dc, 90, 12, Start, Sweep, value, color);
                if (hasInner) Arc(dc, 73, 6, Start, Sweep, (double)GetValue(InnerProperty), ink);
                Write(dc, text, 46, ink, 92, 120);
                Write(dc, caption, 15, muted, 125, 120);
                Write(dc, label, 17, labelColor, 181, 130);
                break;
            case DialKind.Center:
                Ticks(dc, muted);
                Arc(dc, 77, 12, Start, Sweep, value, color);
                Write(dc, text, 54, ink, 85, 125);
                Write(dc, caption, 14, muted, 116, 125);
                Pulse(dc);
                Write(dc, label, 16, labelColor, 185, 120);
                break;
        }
        dc.Pop();
    }

    internal static void Arc(DrawingContext dc, double radius, double width, double from, double sweep, double value, Brush brush)
    {
        Stroke(dc, radius, width, from, sweep, Ui.Brush("Track"), PenLineCap.Round);
        if (value > 0.004) Stroke(dc, radius, width, from, sweep * Math.Min(value, 1), brush, PenLineCap.Round);
    }

    internal static void Stroke(DrawingContext dc, double radius, double width, double from, double degrees, Brush brush, PenLineCap cap)
    {
        var pen = new Pen(brush, width) { StartLineCap = cap, EndLineCap = cap };
        if (degrees >= 359.5) { dc.DrawEllipse(null, pen, new(Middle, Middle), radius, radius); return; }
        var arc = new StreamGeometry();
        using (var g = arc.Open())
        {
            g.BeginFigure(At(radius, from), false, false);
            g.ArcTo(At(radius, from + degrees), new(radius, radius), 0, degrees > 180, SweepDirection.Clockwise, true, false);
        }
        arc.Freeze();
        dc.DrawGeometry(null, pen, arc);
    }

    static Point At(double radius, double degrees)
        => new(Middle + radius * Math.Cos(degrees * Math.PI / 180), Middle + radius * Math.Sin(degrees * Math.PI / 180));

    void Ticks(DrawingContext dc, Brush normal)
    {
        const int count = 30;
        for (var i = 0; i <= count; i++)
        {
            var angle = Start + Sweep * i / count;
            var major = i % 5 == 0;
            dc.DrawLine(new(i >= RedFrom * count - 0.001 ? Ui.Brush("Bad") : normal, major ? 1.8 : 0.9), At(89, angle), At(major ? 97 : 94, angle));
        }
    }

    /// <summary>Son gecikmelerin çizgisi; takılma sıçrama olarak görünür.</summary>
    void Pulse(DrawingContext dc)
    {
        if (pulse.Count < 2) return;
        const double left = 58, right = 142, bottom = 152, height = 22;
        var line = new StreamGeometry();
        using (var g = line.Open())
            for (var i = 0; i < pulse.Count; i++)
            {
                var p = new Point(left + (right - left) * i / (pulse.Count - 1), bottom - height * pulse[i]);
                if (i == 0) g.BeginFigure(p, false, false); else g.LineTo(p, true, true);
            }
        line.Freeze();
        dc.DrawGeometry(null, new Pen(color, 2) { LineJoin = PenLineJoin.Round }, line);
    }

    /// <summary>Yazıyı yatayda ortalar, sığmazsa küçültür.</summary>
    void Write(DrawingContext dc, string s, double size, Brush brush, double centerY, double maxWidth) => Write(this, dc, s, size, brush, centerY, maxWidth);

    internal static void Write(Visual owner, DrawingContext dc, string s, double size, Brush brush, double centerY, double maxWidth)
    {
        if (s == "") return;
        FormattedText Build(double em) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Ui.Face, em, brush, VisualTreeHelper.GetDpi(owner).PixelsPerDip);
        var t = Build(size);
        if (t.Width > maxWidth) t = Build(size * maxWidth / t.Width);
        dc.DrawText(t, new(Middle - t.Width / 2, centerY - t.Height / 2));
    }

    static T Frozen<T>(T value) where T : Freezable { value.Freeze(); return value; }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
