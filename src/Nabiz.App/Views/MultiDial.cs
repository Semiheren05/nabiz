using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

namespace Nabiz.App.Views;

/// <summary>İç içe halkalar ve ortada tek büyük sayı: oyun göstergesinin en az yer kaplayan halkalı biçimi.</summary>
sealed class MultiDial : FrameworkElement
{
    const double Outer = 90, Step = 13, Thick = 8.5;
    IReadOnlyList<(double Value, Brush Brush)> rings = [];
    string text = "", caption = "";

    public void Set(IReadOnlyList<(double Value, Brush Brush)> rings, string text, string caption)
    {
        if (this.text == text && this.caption == caption && this.rings.SequenceEqual(rings)) return;
        (this.rings, this.text, this.caption) = (rings, text, caption);
        AutomationProperties.SetName(this, $"{text} {caption}");
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var side = Math.Min(ActualWidth, ActualHeight);
        if (side <= 0) return;
        dc.PushTransform(new ScaleTransform(side / Dial.Size, side / Dial.Size));
        for (var i = 0; i < rings.Count; i++) Dial.Arc(dc, Outer - i * Step, Thick, Dial.Start, Dial.Sweep, rings[i].Value, rings[i].Brush);
        var room = 1.75 * (Outer - Math.Max(0, rings.Count - 1) * Step - Thick);
        Dial.Write(this, dc, text, 56, Ui.Brush("Ink"), 96, room);
        Dial.Write(this, dc, caption, 19, Ui.Brush("Muted"), 134, room * 0.7);
        dc.Pop();
    }
}
