using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Nabiz.Core;

namespace Nabiz.App.Views;

static class Ui
{
    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    public static Brush LevelBrush(double value, Threshold t) => Brush(t.LevelOf(value) switch
    {
        Level.Red => "Bad", Level.Yellow => "Warn", _ => "Good",
    });

    public static string Ms(double v) => v < 1 ? "<1 ms" : $"{v:0} ms";
    public static string Speed(double mbps) => mbps < 10 ? $"{mbps:0.0} Mb/s" : $"{mbps:0} Mb/s";

    /// <summary>Türkçe virgülü de noktayı da ondalık ayırıcı sayar.</summary>
    public static bool TryNumber(string text, out double value)
        => double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
}
