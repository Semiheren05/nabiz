using System.IO;
using System.Text.Json;
using System.Windows;

namespace Nabiz.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--olc")) await MeasureAndExit();
    }

    /// <summary>Okuyucuları denemek için: 25 sn ölçer, sonucu geçici klasöre yazar.</summary>
    async Task MeasureAndExit()
    {
        using (var monitor = new MonitorService(new SettingsService()))
        {
            monitor.Start();
            await Task.Delay(TimeSpan.FromSeconds(25));
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "nabiz-olcum.json"),
                JsonSerializer.Serialize(monitor.Current, new JsonSerializerOptions { WriteIndented = true }));
        }
        Shutdown();
    }
}
