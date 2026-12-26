namespace Nabiz.Core;

public readonly record struct Box(double X, double Y, double Width, double Height);

public static class OverlayPlacement
{
    const double Margin = 16;

    /// <summary>Kayıtlı konum en az yarısı görünüyorsa korunur, yoksa ana ekranın sol üstüne döner.</summary>
    public static (double X, double Y) Resolve(double? x, double? y, double w, double h,
        IReadOnlyList<Box> screens, Box primary)
    {
        if (x is { } px && y is { } py && screens.Sum(s => Overlap(s, new(px, py, w, h))) >= w * h / 2)
            return (px, py);
        return (primary.X + Margin, primary.Y + Margin);
    }

    /// <summary>Gösterge büyüyünce kenardan taşmasın diye bulunduğu ekranın içine kaydırır.</summary>
    public static (double X, double Y) KeepInside(double x, double y, double w, double h, IReadOnlyList<Box> screens)
    {
        var s = screens.MaxBy(b => Overlap(b, new(x, y, w, h)));
        return (Math.Max(s.X, Math.Min(x, s.X + s.Width - w)), Math.Max(s.Y, Math.Min(y, s.Y + s.Height - h)));
    }

    static double Overlap(Box a, Box b)
        => Math.Max(0, Math.Min(a.X + a.Width, b.X + b.Width) - Math.Max(a.X, b.X))
         * Math.Max(0, Math.Min(a.Y + a.Height, b.Y + b.Height) - Math.Max(a.Y, b.Y));
}
