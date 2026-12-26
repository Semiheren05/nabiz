using System.IO;
using Nabiz.Core;

namespace Nabiz.App;

/// <summary>Geçerli ayarları tutar, değişince kaydeder ve haber verir.</summary>
sealed class SettingsService
{
    readonly SettingsStore store = new(AppPaths.Settings);
    readonly Lock gate = new();
    volatile AppSettings current;

    public SettingsService()
    {
        try { current = store.Load(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("ayarlar", e);
            current = new();
        }
    }

    public AppSettings Current => current;
    public event Action? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        lock (gate)
        {
            current = change(current).Normalize();
            try { store.Save(current); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error("ayarlar", e); }
        }
        Changed?.Invoke();
    }
}
