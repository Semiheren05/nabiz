namespace Nabiz.App.Shell;

/// <summary>Kurulum programı açık Nabız'ı bununla kapatır. Pencereyi kapatmak programı yalnızca gizlerdi.</summary>
static class ExitSignal
{
    public const string Argument = "--kapat";

    /// <returns>Kapandıysa ya da zaten kapalıysa true.</returns>
    public static bool Send(TimeSpan wait)
    {
        Native.PostMessage(Native.Broadcast, SingleInstance.ExitMessage, 0, 0);
        return SingleInstance.WaitUntilFree(wait);
    }
}
