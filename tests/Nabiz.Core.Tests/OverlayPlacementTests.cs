using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class OverlayPlacementTests
{
    static readonly Box Main = new(0, 0, 1920, 1080), Left = new(-1280, 0, 1280, 1024);
    static (double, double) At(double? x, double? y, params Box[] screens) => OverlayPlacement.Resolve(x, y, 300, 40, screens, Main);

    [Fact] public void Kayit_yok() => Assert.Equal((16, 16), At(null, null, Main));
    [Fact] public void Ekran_ici_korunur() => Assert.Equal((800, 500), At(800, 500, Main));
    [Fact] public void Soldaki_ekran_gecerli() => Assert.Equal((-1000, 50), At(-1000, 50, Main, Left));
    [Fact] public void Cikarilmis_ekran() => Assert.Equal((16, 16), At(-1000, 50, Main));
    [Fact] public void Yaridan_fazlasi_disarida() => Assert.Equal((16, 16), At(1800, 500, Main));
    [Fact] public void Iki_ekrana_yayilan_gorunurdur() => Assert.Equal((-150, 50), At(-150, 50, Main, Left));
}
