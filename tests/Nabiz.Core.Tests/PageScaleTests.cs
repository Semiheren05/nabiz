namespace Nabiz.Core.Tests;

public class PageScaleTests
{
    [Theory]
    [InlineData(778, 610, 2, 1)]       // açılış boyutu
    [InlineData(620, 440, 2, 1)]       // küçük pencerede yazı küçülmez, sayfa kayar
    [InlineData(1818, 980, 2, 1.6)]    // tam ekran 1080p: yükseklik belirler
    [InlineData(2458, 1340, 2, 2)]     // tam ekran 1440p: üst sınır
    [InlineData(2458, 1340, 1.35, 1.35)]
    [InlineData(1800, 610, 2, 1)]      // geniş ama alçak
    [InlineData(778, 1300, 2, 1)]      // dar ama uzun
    [InlineData(0, 0, 2, 1)]
    public void Sayfa_pencereye_uyar(double width, double height, double max, double expected)
        => Assert.Equal(expected, PageScale.For(width, height, max), 6);

    [Theory]
    [InlineData(610, 1, 10)]
    [InlineData(300, 1, 10)]
    [InlineData(1300, 1, 30)]
    [InlineData(980, 1.35, 14)]
    public void Uzun_pencerede_daha_cok_satir(double height, double scale, int rows) => Assert.Equal(rows, PageScale.Rows(height, scale));
}
