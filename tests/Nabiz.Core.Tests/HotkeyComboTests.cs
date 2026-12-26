using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class HotkeyComboTests
{
    [Theory]
    [InlineData("Ctrl+Shift+M", true)]
    [InlineData("Alt+F9", true)]
    [InlineData("Shift+A", false)] // büyük harf yazmayı engellerdi
    [InlineData("M", false)]
    [InlineData("Ctrl+", false)]
    [InlineData("Uydurma+M", false)]
    public void Gecerli_kisayol(string combo, bool valid) => Assert.Equal(valid, HotkeyCombo.IsValid(combo));
}
