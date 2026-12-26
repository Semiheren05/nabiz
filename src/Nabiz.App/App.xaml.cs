using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Nabiz.App.Shell;
using Nabiz.App.Views;
using Nabiz.Core;
using Nabiz.Core.Games;

namespace Nabiz.App;

public partial class App : Application
{
    readonly SingleInstance instance = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    SettingsService settings = null!;
    MonitorService? monitor;
    GameService? games;
    UpdateService? updates;
    OverlayWindow? overlay;
    MainWindow? main;
    TrayIcon? tray;
    Hotkey? hotkey;
    string? registeredHotkey;

    public bool IsExiting { get; private set; }
    public bool HotkeyWorks { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = new("tr-TR");
        DispatcherUnhandledException += (_, x) => { Log.Error("arayüz", x.Exception); x.Handled = true; };

        if (e.Args is [FpsPermission.Argument, ..]) { Shutdown(FpsPermission.RunElevated(e.Args)); return; }
        if (e.Args is [Uninstall.Argument, ..]) { Shutdown(Uninstall.Run(e.Args)); return; }
        if (e.Args is [ExitSignal.Argument]) { Shutdown(ExitSignal.Send(TimeSpan.FromSeconds(15))); return; }
        if (e.Args.Contains("--olc")) { await MeasureAndExit(); return; }

        var hidden = e.Args.Contains(AutoStart.HiddenArgument);
        var wait = e.Args.Contains(Elevation.WaitArgument) ? TimeSpan.FromSeconds(10) : TimeSpan.Zero;
        if (!instance.TryAcquire(wait, ShowMain, Exit_)) { Shutdown(); return; }

        settings = new SettingsService();
        if (settings.Current.CpuTempEnabled && !Elevation.IsAdmin && !hidden && Elevation.RestartAsAdmin()) { Exit_(); return; }

        monitor = new MonitorService(settings);
        monitor.AlertRaised += (m, v) => Dispatcher.BeginInvoke(() => Notify(m, v));
        monitor.Start();
        games = new GameService(monitor, settings);
        games.Finished += r => Dispatcher.BeginInvoke(() => NotifyReport(r));
        games.ReportsChanged += () => Dispatcher.BeginInvoke(() => main?.LoadReports());
        games.Start();
        updates = new UpdateService(settings, () => games.Measured is not null);
        updates.Available += v => Dispatcher.BeginInvoke(() => tray?.Notify($"Nabız {v} hazır. İndirme sayfasını açmak için tıkla.", UpdateService.OpenDownloadPage));
        updates.Start();
        // İşlemci sıcaklığı açıkken kayıt yerine aşağıdaki görev kullanılır.
        AutoStart.Repair(settings.Current is { StartWithWindows: true, CpuTempEnabled: false });
        tray = new TrayIcon(ShowMain, ToggleOverlay, Exit_);
        hotkey = new Hotkey();
        ApplySettings();
        settings.Changed += () => Dispatcher.BeginInvoke(ApplySettings);
        if (!hidden && Elevation.IsAdmin && settings.Current is { StartWithWindows: true, CpuTempEnabled: true }
            && AutoStart.Apply(true, true) is { } problem && wait > TimeSpan.Zero)
            tray.Notify($"Windows'la açılınca işlemci sıcaklığı görünmez. {problem}");
        timer.Tick += (_, _) => Render();
        timer.Start();
        if (!hidden) ShowMain();
    }

    void Render()
    {
        if (overlay is { IsVisible: true }) overlay.Render(monitor!.Current, games!.Current);
        main?.Render();
    }

    void ApplySettings()
    {
        if (IsExiting) return;
        var s = settings.Current;
        if (ThemeResources.Apply(s.Theme))
        {
            main?.OnThemeChanged();
            if (overlay is not null) ThemeResources.Redraw(overlay);
        }
        if (s.Hotkey != registeredHotkey || !HotkeyWorks)
        {
            HotkeyWorks = hotkey!.TryRegister(s.Hotkey, ToggleOverlay);
            if (!HotkeyWorks && s.Hotkey != registeredHotkey)
                tray!.Notify($"{s.Hotkey} kısayolunu başka bir program kullanıyor. Ayarlardan değiştirebilirsin.");
            registeredHotkey = s.Hotkey;
        }
        if (s.OverlayVisible)
        {
            overlay ??= new OverlayWindow(settings);
            overlay.Render(monitor!.Current, games!.Current);
            overlay.Show();
        }
        else overlay?.Hide();
        main?.LoadSettings();
    }

    void ToggleOverlay() => settings.Update(s => s with { OverlayVisible = !s.OverlayVisible });

    public void MoveOverlay()
    {
        if (!settings.Current.OverlayVisible) settings.Update(s => s with { OverlayVisible = true });
        ApplySettings();
        overlay!.BeginMove();
    }

    void ShowMain()
    {
        if (monitor is null) return;
        main ??= new MainWindow(this, monitor, games!, settings);
        main.Show();
        if (main.WindowState == WindowState.Minimized) main.WindowState = WindowState.Normal;
        main.Activate();
    }

    void NotifyReport(GameReport report)
    {
        if (!settings.Current.GameNotifications) return;
        tray?.Notify($"{report.Game} raporu hazır. {Ui.FpsText(report)}", () => { ShowMain(); main?.ShowReport(report.Id); });
    }

    void Notify(AlertMetric metric, double value)
    {
        if (!settings.Current.Notifications) return;
        tray?.Notify(metric switch
        {
            AlertMetric.Ping => $"Gecikme {value:0} ms, sınırın üstünde",
            AlertMetric.CpuTemp => $"İşlemci {value:0}°, sınırın üstünde",
            _ => $"Ekran kartı {value:0}°, sınırın üstünde",
        });
    }

    /// <summary>İzin verilirse ayarı kaydeder; gerekirse yönetici olarak yeniden açılır.</summary>
    public bool EnableCpuTemp()
    {
        if (!Elevation.IsAdmin && !Elevation.RestartAsAdmin()) return false;
        settings.Update(s => s with { CpuTempEnabled = true });
        if (!Elevation.IsAdmin) Exit_();
        return true;
    }

    void Exit_()
    {
        if (IsExiting) return;
        IsExiting = true;
        timer.Stop();
        hotkey?.Dispose();
        tray?.Dispose();
        overlay?.Close();
        main?.Close();
        updates?.Dispose();
        games?.Dispose();
        monitor?.Dispose();
        instance.Dispose();
        Shutdown();
    }

    /// <summary>Okuyucuları denemek için: 25 sn ölçer, sonucu geçici klasöre yazar.</summary>
    async Task MeasureAndExit()
    {
        using (var m = new MonitorService(new SettingsService()))
        {
            m.Start();
            await Task.Delay(TimeSpan.FromSeconds(25));
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "nabiz-olcum.json"),
                JsonSerializer.Serialize(m.Current, new JsonSerializerOptions { WriteIndented = true }));
        }
        Shutdown();
    }
}
