using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Nabiz.Core;
using Nabiz.Core.Games;

namespace Nabiz.App.Views;

static class Ui
{
    public static readonly Typeface Face = new((FontFamily)Application.Current.Resources["Face"], FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    /// <summary>Sınır aşılmadıkça ölçümün kendi rengi.</summary>
    public static Brush OwnBrush(string own, double value, Threshold t) => t.LevelOf(value) == Level.Normal ? Brush(own) : LevelBrush(value, t);

    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    public static Brush LevelBrush(double value, Threshold t) => Brush(t.LevelOf(value) switch
    {
        Level.Red => "Bad", Level.Yellow => "Warn", _ => "Good",
    });

    /// <summary>Bir rengin zemine doğru koyulaşan tonları; program halkasının dilimleri için.</summary>
    public static IReadOnlyList<Brush> Shades(string key, int count)
    {
        var (from, to) = (((SolidColorBrush)Brush(key)).Color, ((SolidColorBrush)Brush("Track")).Color);
        return [.. Enumerable.Range(0, count).Select(i =>
        {
            var k = 0.72 * i / Math.Max(1, count - 1);
            byte Mix(byte a, byte b) => (byte)(a + (b - a) * k);
            var brush = new SolidColorBrush(Color.FromRgb(Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B)));
            brush.Freeze();
            return (Brush)brush;
        })];
    }

    public static string Ms(double v) => v < 1 ? "<1 ms" : $"{v:0} ms";
    public static string Speed(double mbps) => mbps < 10 ? $"{mbps:0.0} Mb/s" : $"{mbps:0} Mb/s";

    public static string Duration(double seconds)
    {
        var minutes = (int)Math.Round(seconds / 60);
        return minutes < 60 ? $"{minutes} dk" : minutes % 60 == 0 ? $"{minutes / 60} sa" : $"{minutes / 60} sa {minutes % 60} dk";
    }

    public static string FpsText(GameReport r)
        => r.AverageFps is not { } avg ? "FPS okunamadı" : $"FPS ort. {avg:0}" + (r.LowFps is { } low ? $" · en kötü anlarda {low:0}" : "");

    /// <summary>Türkçe virgülü de noktayı da ondalık ayırıcı sayar.</summary>
    public static bool TryNumber(string text, out double value)
        => double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
}
