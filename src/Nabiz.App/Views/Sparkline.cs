using System.Windows;
using System.Windows.Media;

namespace Nabiz.App.Views;

/// <summary>Son 5 dakikanın hafif çizgi grafiği. Ölçüm olmayan yerde çizgi kopar.</summary>
sealed class Sparkline : FrameworkElement
{
    const int Capacity = 300;

    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(nameof(Values),
        typeof(IReadOnlyList<double?>), typeof(Sparkline), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum),
        typeof(double), typeof(Sparkline), new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke),
        typeof(Brush), typeof(Sparkline), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double?>? Values { get => (IReadOnlyList<double?>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (Values is not { Count: > 0 } values || ActualWidth <= 0 || Maximum <= 0) return;

        var step = ActualWidth / (Capacity - 1);
        var offset = Capacity - values.Count;
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            var drawing = false;
            for (var i = 0; i < values.Count; i++)
            {
                if (values[i] is not { } v) { drawing = false; continue; }
                var p = new Point((offset + i) * step, 1 + (ActualHeight - 2) * (1 - Math.Clamp(v / Maximum, 0, 1)));
                if (drawing) g.LineTo(p, true, true);
                else g.BeginFigure(p, false, false);
                drawing = true;
            }
        }
        geometry.Freeze();
        dc.DrawGeometry(null, new Pen(Stroke, 1.5) { LineJoin = PenLineJoin.Round }, geometry);
    }
}
