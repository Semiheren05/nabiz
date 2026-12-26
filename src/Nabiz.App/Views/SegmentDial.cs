using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace Nabiz.App.Views;

/// <summary>Halkanın bir dilimi; başı ve sonu 0-1 arasındadır.</summary>
readonly record struct Segment(double From, double To, Brush Brush);

/// <summary>Kadrandaki bir satır yazı. Konum ve boyut 200x200'lük alana göredir.</summary>
readonly record struct DialText(string Text, double Size, Brush Brush, double Y, double MaxWidth = 120);

/// <summary>Dilimli halka: program payları, uyarı bölgeleri ve oyundaki takılmalar.</summary>
sealed class SegmentDial : FrameworkElement
{
    IReadOnlyList<Segment> segments = [];
    IReadOnlyList<DialText> texts = [];

    /// <summary>Tam halka; değilse alttan açık 270 derecelik kadran.</summary>
    public bool Full { get; set; }

    public void Set(IReadOnlyList<Segment> segments, IReadOnlyList<DialText> texts, string name)
    {
        if (this.segments.SequenceEqual(segments) && this.texts.SequenceEqual(texts)) return;
        (this.segments, this.texts) = (segments, texts);
        AutomationProperties.SetName(this, name);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available)
    {
        var side = Math.Min(available.Width, available.Height);
        if (!double.IsFinite(side)) side = Dial.Size;
        return new(side, side);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var side = Math.Min(ActualWidth, ActualHeight);
        if (side <= 0) return;
        dc.PushTransform(new ScaleTransform(side / Dial.Size, side / Dial.Size));
        var (radius, width, start, sweep) = Full ? (88.0, 18.0, -90.0, 360.0) : (90.0, 12.0, Dial.Start, Dial.Sweep);
        Dial.Arc(dc, radius, width, start, sweep, 0, Brushes.Transparent);
        const double gap = 1.5;
        foreach (var s in segments)
        {
            var degrees = sweep * (s.To - s.From);
            if (degrees < 0.7) continue;
            Dial.Stroke(dc, radius, width, start + sweep * s.From, degrees > 3 * gap ? degrees - gap : degrees, s.Brush, PenLineCap.Flat);
        }
        foreach (var t in texts) Dial.Write(this, dc, t.Text, t.Size, t.Brush, t.Y, t.MaxWidth);
        dc.Pop();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}

/// <summary>Son bir saatin çizgisi; her lag anı bir sıçramadır.</summary>
sealed class LagStrip : FrameworkElement
{
    IReadOnlyList<double> marks = [];

    public void Set(IReadOnlyList<double> marks)
    {
        if (this.marks.SequenceEqual(marks)) return;
        this.marks = marks;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 20) return;
        var ground = ActualHeight - 3;
        dc.DrawLine(new(Ui.Brush("Track"), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new(2, ground), new(ActualWidth - 2, ground));
        var pen = new Pen(Ui.Brush("Bad"), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        foreach (var m in marks)
        {
            var x = 4 + (ActualWidth - 8) * m;
            dc.DrawLine(pen, new(x, ground), new(x, 4));
        }
    }
}
