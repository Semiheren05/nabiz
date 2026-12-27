using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Nabiz.App.Views;

/// <summary>Üst çubuktaki nabız: her saniyelik gecikme bir atıştır, gecikme arttıkça atış büyür.</summary>
sealed class PulseLine : FrameworkElement
{
    const double Step = 34;
    const int Capacity = 60;
    readonly List<double> beats = [];
    readonly TranslateTransform slide = new();
    readonly DrawingVisual line = new();
    Brush color = Brushes.White;

    public PulseLine()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
        line.Transform = slide;
        AddVisualChild(line);
        SizeChanged += (_, _) => Draw();
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => line;

    /// <param name="height">0-1: gecikmenin kadrandaki yeri. Cevap yoksa 1.</param>
    /// <param name="flow">Kapalıyken çizgi kaymadan yenilenir; oyun sırasında ekran kartını yormaz.</param>
    public void Push(double height, Brush brush, bool flow)
    {
        beats.Add(Math.Clamp(height, 0, 1));
        if (beats.Count > Capacity) beats.RemoveAt(0);
        color = brush;
        Draw();
        if (flow && SystemParameters.ClientAreaAnimation)
        {
            var move = new DoubleAnimation(Step, 0, new Duration(TimeSpan.FromSeconds(1)));
            Timeline.SetDesiredFrameRate(move, 30);
            slide.BeginAnimation(TranslateTransform.XProperty, move);
        }
        else slide.BeginAnimation(TranslateTransform.XProperty, null);
    }

    public void Recolor(Brush brush) { color = brush; Draw(); }

    void Draw()
    {
        using var dc = line.RenderOpen();
        var (w, h) = (ActualWidth, ActualHeight);
        if (w <= 0 || h <= 0) return;
        var middle = h / 2;
        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            g.BeginFigure(new(-Step, middle), false, false);
            var visible = Math.Min(beats.Count, (int)(w / Step) + 2);
            for (var i = 0; i < visible; i++)
            {
                var x = w - (visible - i) * Step;
                // En küçük atış da görünsün; en büyüğü yüksekliği doldurur.
                var a = (0.22 + 0.72 * beats[beats.Count - visible + i]) * middle;
                g.LineTo(new(x + 9, middle), true, true);
                g.LineTo(new(x + 13, middle - a), true, true);
                g.LineTo(new(x + 19, middle + a * 0.8), true, true);
                g.LineTo(new(x + 23, middle), true, true);
            }
            g.LineTo(new(w, middle), true, true);
        }
        shape.Freeze();
        dc.DrawGeometry(null, new Pen(color, 1.8) { LineJoin = PenLineJoin.Round }, shape);
    }

    // Aynı bilgi Genel sayfasında yazıyla var; ekran okuyucuda her saniye değişen bir öğe olmasın.
    protected override AutomationPeer? OnCreateAutomationPeer() => null;
}
