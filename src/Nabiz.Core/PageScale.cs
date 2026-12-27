namespace Nabiz.Core;

/// <summary>Pencere büyüyünce sayfaların ne kadar büyüyeceği. Ölçüler rayın ve üst çubuğun dışında kalan alandır.</summary>
public static class PageScale
{
    const double BaseWidth = 778, BaseHeight = 610, RowHeight = 31, AroundRows = 280;
    const int MinRows = 10, MaxRows = 30;

    /// <summary>İki yönde de sığan en büyük oran. Pencere sürüklenirken her pikselde değişmesin diye 0,05'lik adımlarla.</summary>
    public static double For(double width, double height, double max)
        => Math.Clamp(Math.Floor(Math.Min(width / BaseWidth, height / BaseHeight) * 20 + 1e-9) / 20, 1, max);

    public static int Rows(double height, double scale) => Math.Clamp((int)((height / scale - AroundRows) / RowHeight), MinRows, MaxRows);
}
