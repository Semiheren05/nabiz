using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Nabiz.App.Readers;
using Nabiz.App.Shell;
using Nabiz.Core;
using Nabiz.Core.Games;

namespace Nabiz.App.Views;

sealed record Card(string Title, string Value, string Detail, Brush Brush);
sealed record Graph(string Title, IReadOnlyList<double?> Values, double Maximum);
sealed record ProgramRow(string Name, string Cpu, string Ram, string Gpu);

sealed record ReportRow(GameReport Report, string Title, string Detail);

public partial class MainWindow : Window
{
    readonly App app;
    readonly MonitorService monitor;
    readonly GameService games;
    readonly SettingsService settings;
    readonly DispatcherTimer programTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    ProcessReader? processReader;
    IReadOnlyList<ProcessUsage> processes = [];
    bool readingProcesses, loading, reportsStale;
    string? shownReport;
    CancellationTokenSource? speedTest;

    internal MainWindow(App app, MonitorService monitor, GameService games, SettingsService settings)
    {
        (this.app, this.monitor, this.games, this.settings) = (app, monitor, games, settings);
        InitializeComponent();
        programTimer.Tick += (_, _) => ReadPrograms();
        IsVisibleChanged += (_, _) => { UpdateProgramTimer(); if (IsVisible && reportsStale) LoadReports(); Render(); };
        StateChanged += (_, _) => { UpdateProgramTimer(); Render(); };
        LoadSettings();
        ShowSpeed();
        LoadReports();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var dark = 1;
        Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int));
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        SaveLimits();
        if (!app.IsExiting) { e.Cancel = true; Hide(); }
        else speedTest?.Cancel();
        base.OnClosing(e);
    }

    bool Showing => IsVisible && WindowState != WindowState.Minimized;

    // ---- Genel ve Bağlantı ----

    public void Render()
    {
        if (!Showing) return;
        var d = monitor.Current;
        if (Tabs.SelectedIndex == 0) RenderGeneral(d);
        else if (Tabs.SelectedIndex == 1) RenderConnection(d);
        else if (GamesTab.IsSelected) RenderGames();
    }

    void RenderGeneral(Snapshot d)
    {
        var (s, h, ink) = (settings.Current, d.Hardware, Ui.Brush("Ink"));
        var cards = new List<Card>();
        if (d.InternetMs is { } ms) cards.Add(new("İnternet", Ui.Ms(ms), d.Diagnosis.Text, Ui.LevelBrush(ms, s.Ping)));
        else if (d.Ping is not null) cards.Add(new("İnternet", "Cevap yok", d.Diagnosis.Text, Ui.Brush("Bad")));

        if (h?.CpuTemp is { } ct) cards.Add(new("İşlemci", $"{ct:0}°", h.CpuLoad is { } l ? $"%{l:0} kullanımda" : "", Ui.LevelBrush(ct, s.CpuTemp)));
        else if (h?.CpuLoad is { } load) cards.Add(new("İşlemci", $"%{load:0}", "kullanımda", ink));

        if (h?.GpuTemp is { } gt) cards.Add(new("Ekran kartı", $"{gt:0}°", h.GpuLoad is { } l ? $"%{l:0} kullanımda" : "", Ui.LevelBrush(gt, s.GpuTemp)));
        else if (h?.GpuLoad is { } load) cards.Add(new("Ekran kartı", $"%{load:0}", "kullanımda", ink));

        if (h is { RamUsedGb: { } ram, RamTotalGb: { } ramTotal }) cards.Add(new("RAM", $"{ram:0.0} GB", $"toplam {ramTotal:0} GB", ink));
        if (h?.GpuMemUsedMb is { } vram) cards.Add(new("Ekran kartı belleği", $"{vram / 1024:0.0} GB",
            h.GpuMemTotalMb is { } total ? $"toplam {total / 1024:0} GB" : "", ink));
        if (d is { DownMbps: { } down, UpMbps: { } up }) cards.Add(new("Trafik", $"↓ {Ui.Speed(down)}", $"↑ {Ui.Speed(up)}", ink));
        foreach (var (name, used) in d.DiskUsedPercent) cards.Add(new($"Disk {name}", $"%{used:0}", "dolu", ink));
        Cards.ItemsSource = cards;

        var ping = monitor.HistoryOf(GraphMetric.Ping);
        Graphs.ItemsSource = new Graph[]
        {
            new("Gecikme", ping, Math.Max(s.Ping.Red, ping.Max() ?? 0)),
            new("İşlemci kullanımı", monitor.HistoryOf(GraphMetric.CpuLoad), 100),
            new("İşlemci sıcaklığı", monitor.HistoryOf(GraphMetric.CpuTemp), 100),
            new("Ekran kartı kullanımı", monitor.HistoryOf(GraphMetric.GpuLoad), 100),
            new("Ekran kartı sıcaklığı", monitor.HistoryOf(GraphMetric.GpuTemp), 100),
        }.Where(g => g.Values.Any(v => v.HasValue)).ToList();
    }

    void RenderConnection(Snapshot d)
    {
        VerdictText.Text = d.Diagnosis.Text;
        VerdictText.Foreground = Ui.Brush(d.Diagnosis.Verdict switch
        {
            Verdict.Good => "Good", Verdict.Measuring => "Muted", _ => "Bad",
        });
        LinkText.Text = string.Join('\n', new[] { Describe("Modem", d.Diagnosis.Gateway), Describe("İnternet", d.Diagnosis.Internet) }.OfType<string>());

        var events = monitor.LagEvents;
        NoLag.Visibility = events.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LagList.ItemsSource = events.Select(e => $"{e.Time:HH:mm:ss}   {e.Text}").ToList();
    }

    static string? Describe(string name, LinkStats? s) => s switch
    {
        null => null,
        { MedianMs: null } => $"{name}: cevap yok",
        _ => $"{name}: {Ui.Ms(s.MedianMs.Value)}, dalgalanma {s.JitterMs ?? 0:0} ms, kayıp %{s.LossRatio * 100:0}",
    };

    // ---- Hız testi ----

    async void OnSpeedTest(object sender, RoutedEventArgs e)
    {
        if (speedTest is not null) { speedTest.Cancel(); return; }

        using var cancel = speedTest = new CancellationTokenSource();
        SpeedButton.Content = "İptal";
        SpeedText.Text = "Ölçülüyor…";
        monitor.PauseDetective = true;
        var running = true;
        try
        {
            var progress = new Progress<double>(v => { if (running) SpeedText.Text = $"Ölçülüyor… {Ui.Speed(v)}"; });
            var (down, up) = await new SpeedTest().RunAsync(progress, cancel.Token);
            running = false;
            if (down is null || up is null) SpeedText.Text = "Test yapılamadı";
            else
            {
                settings.Update(s => s with { SpeedDownMbps = down, SpeedUpMbps = up });
                ShowSpeed();
            }
        }
        catch (OperationCanceledException) { running = false; ShowSpeed(); }
        finally
        {
            monitor.PauseDetective = false;
            speedTest = null;
            SpeedButton.Content = "Testi başlat";
        }
    }

    void ShowSpeed() => SpeedText.Text = settings.Current is { SpeedDownMbps: { } d, SpeedUpMbps: { } u }
        ? $"Son sonuç: ↓ {Ui.Speed(d)}   ↑ {Ui.Speed(u)}" : "Henüz test yapılmadı";

    // ---- Programlar ----

    void OnTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != Tabs || !IsLoaded) return;
        UpdateProgramTimer();
        Render();
    }

    void UpdateProgramTimer()
    {
        var run = Showing && ProgramsTab.IsSelected;
        if (run == programTimer.IsEnabled) return;
        programTimer.IsEnabled = run;
        processReader = run ? new() : null;
        if (run) ReadPrograms();
    }

    async void ReadPrograms()
    {
        if (readingProcesses || processReader is not { } reader) return;
        readingProcesses = true;
        try
        {
            var result = await Task.Run(reader.Read);
            if (result.Count > 0) processes = result;
            ShowPrograms();
        }
        catch (Exception e) { Log.Error("programlar", e); }
        finally { readingProcesses = false; }
    }

    void OnSortChanged(object sender, SelectionChangedEventArgs e) { if (IsLoaded) ShowPrograms(); }

    void ShowPrograms() => Programs.ItemsSource = ProcessGrouping.Top(processes, (SortKey)SortBox.SelectedIndex)
        .Select(p => new ProgramRow(p.Name, $"%{p.CpuPercent:0.0}",
            p.RamMb >= 1024 ? $"{p.RamMb / 1024:0.0} GB" : $"{p.RamMb:0} MB", p.GpuPercent is { } g ? $"%{g:0}" : "")).ToList();

    // ---- Oyunlar ----

    void RenderGames()
    {
        var on = settings.Current.FpsEnabled;
        GameStatus.Text = !on ? "FPS ölçümü kapalı. Ayarlar sekmesindeki Oyun bölümünden açabilirsin."
            : FpsProblem ?? BlockedText(games.Blocker) ?? (games.Measured is { } g
                ? g.Failed ? $"{g.Name} için FPS okunamadı. Ayrıntı hata günlüğünde." : $"Ölçülüyor: {g.Name}"
                : "Oyun bekleniyor. Tam ekran oyunlar kendiliğinden tanınır.");
        var app = on ? games.LastSeen : null;
        MarkPanel.Visibility = app is null ? Visibility.Collapsed : Visibility.Visible;
        if (app is null) return;
        MarkName.Text = $"Son program: {GameDetector.DisplayName(app)}";
        (MarkGame.Tag, MarkNotGame.Tag) = (app.ExeName, app.ExeName);
        bool Listed(string[] list) => list.Contains(app.ExeName, StringComparer.OrdinalIgnoreCase);
        (MarkGame.IsEnabled, MarkNotGame.IsEnabled) = (!Listed(settings.Current.Games), !Listed(settings.Current.NotGames));
    }

    static string? BlockedText(string? exe) => exe is null ? null
        : AntiCheat.IsGuard(exe) ? $"{(exe.StartsWith("faceit", StringComparison.OrdinalIgnoreCase) ? "FACEIT" : "Riot Vanguard")} açık olduğu için FPS ölçümü durduruldu. Kapatınca kendiliğinden devam eder."
        : $"{exe} hile korumalı bir oyun olduğu için FPS ölçümü durduruldu. Oyun kapanınca devam eder; yine de ölçmek istersen oyunu öne getirip burada \"Bu bir oyun\"a bas.";

    void OnMarkGame(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is not string exe) return;
        if (sender == MarkGame && AntiCheat.IsProtected(exe) && MessageBox.Show(this,
            $"{exe} hile korumalı bir oyun. Nabız oyunun içine girmez, ama korumanın FPS ölçümünü kabul edeceği garanti değildir ve en kötü durumda hesabın ceza alabilir.\n\nYine de bu oyunda FPS ölçülsün mü?",
            "Hile korumalı oyun", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        settings.Update(s => s.MarkGame(exe, sender == MarkGame));
        RenderGames();
    }

    public void LoadReports()
    {
        reportsStale = !IsVisible && IsLoaded;
        if (reportsStale) return;
        var selected = (Reports.SelectedItem as ReportRow)?.Report.Id;
        var rows = games.Reports.LoadAll().Select(r => new ReportRow(r, r.Game,
            $"{r.Start.LocalDateTime:d MMM HH:mm} · {Ui.Duration(r.PlayedSeconds)}" + (r.AverageFps is { } fps ? $" · {fps:0} FPS" : ""))).ToList();
        Reports.ItemsSource = rows;
        Reports.SelectedItem = rows.FirstOrDefault(r => r.Report.Id == selected) ?? rows.FirstOrDefault();
        NoReports.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ReportArea.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    public void ShowReport(string id)
    {
        if (reportsStale) LoadReports();
        GamesTab.IsSelected = true;
        Reports.SelectedItem = Reports.Items.OfType<ReportRow>().FirstOrDefault(r => r.Report.Id == id) ?? Reports.SelectedItem;
    }

    void OnReportSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Reports.SelectedItem is not ReportRow { Report: var r }) return;
        ReportTitle.Text = $"{r.Game} · {Ui.Duration(r.PlayedSeconds)}";
        var facts = new List<string>();
        if (r.MaxGpuTemp is { } gpu) facts.Add($"GPU en çok {gpu:0}°");
        if (r.MaxCpuTemp is { } cpu) facts.Add($"CPU en çok {cpu:0}°");
        facts.Add(r.HitchCount == 0 ? "takılma yok" : $"{r.HitchCount} takılma");
        if (r.DropCount > 0) facts.Add($"{r.DropCount} FPS düşüşü");
        if (r.NetworkEvents.Count > 0) facts.Add($"{r.NetworkEvents.Count} bağlantı sorunu");
        ReportSummary.Text = $"{Ui.FpsText(r)}\n{string.Join(" · ", facts)}";
        ReportCompare.Text = r.CompareWith(Reports.Items.OfType<ReportRow>().Select(x => x.Report)) ?? "";

        static List<string> Lines(IEnumerable<ReportEvent> events) => [.. events.Select(x => $"{x.Time.LocalDateTime:HH:mm:ss}   {x.Text}")];
        var hitches = Lines(r.Hitches);
        var more = r.HitchCount + r.DropCount - r.Hitches.Count;
        if (more > 0) hitches.Add($"ve {more} olay daha");
        (Hitches.ItemsSource, NetworkEvents.ItemsSource) = (hitches, Lines(r.NetworkEvents));
        HitchHeading.Visibility = hitches.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NetworkHeading.Visibility = r.NetworkEvents.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (shownReport != r.Id) ReportView.ScrollToTop();
        shownReport = r.Id;
    }

    void OnDeleteReport(object sender, RoutedEventArgs e)
    {
        if (Reports.SelectedItem is not ReportRow { Report: var r }) return;
        if (games.Measured?.ReportId == r.Id)
        {
            MessageBox.Show(this, "Bu oyun hâlâ sürüyor. Raporunu oyun bitince silebilirsin.", "Raporu sil", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show(this, $"{r.Game} oyununun {r.Start.LocalDateTime:d MMMM HH:mm} raporu kalıcı olarak silinsin mi?", "Raporu sil",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { games.Reports.Delete(r.Id); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Log.Error("rapor", x); }
        LoadReports();
    }

    /// <summary>FPS açık olduğu halde ölçülemiyorsa nedeni.</summary>
    static string? FpsProblem => PresentMonRunner.Problem() ?? FpsPermission.State switch
    {
        FpsAccess.NeedsSignOut => "İzin verildi. Geçerli olması için Windows oturumunu kapatıp aç.",
        FpsAccess.None => "Windows izni yok. FPS ölçümünü kapatıp yeniden açarak izin verebilirsin.",
        _ => null,
    };

    async void OnFps(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        if (FpsOn.IsChecked != true) { settings.Update(s => s with { FpsEnabled = false }); return; }

        if (PresentMonRunner.Problem() is not null) { SetQuietly(FpsOn, false); FpsNote.Text = PresentMonRunner.Problem(); return; }
        if (FpsPermission.State == FpsAccess.None)
        {
            var answer = MessageBox.Show(this,
                "FPS, Windows'un performans kayıtlarından okunur. Bunun için hesabın \"Performans Günlüğü Kullanıcıları\" grubuna eklenir.\n\n" +
                "• Yönetici onayı bir kez istenir.\n• Windows oturumunu kapatıp açman gerekir.\n" +
                "• Bundan sonra senin hesabınla çalışan her program bu kayıtları başlatıp okuyabilir.\n\n" +
                "İzni istediğin zaman buradan geri alabilirsin. Nabız oyunun içine girmez, ama her oyunun hile korumasının bunu kabul edeceği garanti değildir.\n\nDevam edilsin mi?",
                "FPS ölçümü", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes || !await Request(true)) { SetQuietly(FpsOn, false); return; }
        }
        settings.Update(s => s with { FpsEnabled = true, OverlayItems = s.OverlayItems.Contains("fps") ? s.OverlayItems : ["fps", .. s.OverlayItems] });
    }

    async Task<bool> Request(bool grant)
    {
        var result = await FpsPermission.RequestAsync(grant);
        if (result == false)
            MessageBox.Show(this, "Windows grup üyeliğini değiştiremedi. Bilgisayarı bir kurum yönetiyorsa bu engellenmiş olabilir.",
                "FPS ölçümü", MessageBoxButton.OK, MessageBoxImage.Warning);
        return result == true;
    }

    async void OnRevokeFps(object sender, RoutedEventArgs e)
    {
        if (!await Request(false)) return;
        settings.Update(s => s with { FpsEnabled = false });
        MessageBox.Show(this, "İzin geri alındı. Windows oturumunu kapatıp açınca tamamen geçerli olur.", "FPS ölçümü", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ---- Ayarlar ----

    public void LoadSettings()
    {
        loading = true;
        var s = settings.Current;
        OverlayOn.IsChecked = s.OverlayVisible;
        foreach (var box in Items.Children.OfType<CheckBox>()) box.IsChecked = s.OverlayItems.Contains((string)box.Tag);
        Opacity_.Value = s.OverlayOpacity;
        HotkeyBox.Text = s.Hotkey;
        HotkeyProblem.Text = app.HotkeyWorks ? "" : "Bu kısayolu başka bir program kullanıyor.";
        // Kullanıcı sınır yazarken ya da hatayı düzeltirken yazdığını silme.
        if (LimitProblem.Text == "" && !new[] { PingY, PingR, CpuY, CpuR, GpuY, GpuR }.Any(b => b.IsKeyboardFocusWithin)) ShowLimits(s);
        NotifyOn.IsChecked = s.Notifications;
        CpuTempOn.IsChecked = s.CpuTempEnabled;
        CpuTempNote.Text = !s.CpuTempEnabled ? "PawnIO sürücüsü ve yönetici izni gerekir."
            : !Elevation.IsPawnIoInstalled ? "PawnIO kurulu değil. pawnio.eu adresinden kurup programı yeniden aç."
            : !Elevation.IsAdmin ? "Program yönetici olarak açılmadığı için şu an okunamıyor." : "Açık.";
        StartupOn.IsChecked = s.StartWithWindows;
        FpsOn.IsChecked = s.FpsEnabled;
        FpsNote.Text = !s.FpsEnabled ? "Oyunda FPS'i gösterir, takılmaları bulur ve oyun bitince rapor hazırlar." + (FpsPermission.State == FpsAccess.None ? " Bir kez yönetici onayı gerekir." : "")
            : FpsProblem ?? "Açık. Tam ekran oyunlarda kendiliğinden çalışır.";
        RevokeFps.Visibility = !Elevation.IsAdmin && FpsPermission.State != FpsAccess.None ? Visibility.Visible : Visibility.Collapsed;
        BottleneckOn.IsChecked = s.BottleneckLine;
        GameNotifyOn.IsChecked = s.GameNotifications;
        UpdateOn.IsChecked = s.UpdateCheck;
        var newer = UpdatePolicy.Available(UpdateService.Current, s);
        UpdateNote.Text = newer is null ? $"Sürüm {UpdateService.Current}. Günde bir kez GitHub'dan sürüm numarasına bakılır, hiçbir şey indirilmez."
            : $"Nabız {newer} hazır. Sende {UpdateService.Current} var.";
        UpdateButton.Visibility = newer is null ? Visibility.Collapsed : Visibility.Visible;
        loading = false;
    }

    void ShowLimits(AppSettings s)
    {
        (PingY.Text, PingR.Text) = ($"{s.Ping.Yellow}", $"{s.Ping.Red}");
        (CpuY.Text, CpuR.Text) = ($"{s.CpuTemp.Yellow}", $"{s.CpuTemp.Red}");
        (GpuY.Text, GpuR.Text) = ($"{s.GpuTemp.Yellow}", $"{s.GpuTemp.Red}");
    }

    /// <summary>Kutuyu, kullanıcı değiştirmiş gibi kaydetmeden ayarlar.</summary>
    void SetQuietly(CheckBox box, bool value)
    {
        loading = true;
        box.IsChecked = value;
        loading = false;
    }

    void OnToggle(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        settings.Update(s => s with { OverlayVisible = OverlayOn.IsChecked == true, Notifications = NotifyOn.IsChecked == true,
            BottleneckLine = BottleneckOn.IsChecked == true, GameNotifications = GameNotifyOn.IsChecked == true,
            UpdateCheck = UpdateOn.IsChecked == true });
    }

    void OnDownloadPage(object sender, RoutedEventArgs e) => UpdateService.OpenDownloadPage();

    void OnItem(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        var selected = Items.Children.OfType<CheckBox>().Where(b => b.IsChecked == true).Select(b => (string)b.Tag).ToArray();
        if (selected.Length == 0) { SetQuietly((CheckBox)sender, true); return; } // en az bir değer kalmalı
        settings.Update(s => s with { OverlayItems = selected });
    }

    void OnOpacity(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!loading && IsLoaded) settings.Update(s => s with { OverlayOpacity = Math.Round(e.NewValue, 2) });
    }

    void OnHotkey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab) return;
        e.Handled = true;
        if (Hotkey.Describe(e) is { } combo && HotkeyCombo.IsValid(combo)) settings.Update(s => s with { Hotkey = combo });
    }

    void OnMove(object sender, RoutedEventArgs e) => app.MoveOverlay();

    void OnLimitKey(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) SaveLimits(); }
    void OnLimit(object sender, RoutedEventArgs e) => SaveLimits();

    void SaveLimits()
    {
        if (loading) return;
        static Threshold? Read(TextBox y, TextBox r)
            => Ui.TryNumber(y.Text, out var a) && Ui.TryNumber(r.Text, out var b) && new Threshold(a, b) is { IsValid: true } t ? t : null;

        var (ping, cpu, gpu) = (Read(PingY, PingR), Read(CpuY, CpuR), Read(GpuY, GpuR));
        LimitProblem.Text = ping is null || cpu is null || gpu is null ? "Kırmızı sınır sarıdan büyük olmalı" : "";
        var now = settings.Current;
        var next = now with { Ping = ping ?? now.Ping, CpuTemp = cpu ?? now.CpuTemp, GpuTemp = gpu ?? now.GpuTemp };
        if (next != now) settings.Update(s => s with { Ping = next.Ping, CpuTemp = next.CpuTemp, GpuTemp = next.GpuTemp });
    }

    void OnCpuTemp(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        if (CpuTempOn.IsChecked != true)
        {
            settings.Update(s => s with { CpuTempEnabled = false });
            ApplyStartup(settings.Current.StartWithWindows);
            LoadSettings();
            return;
        }

        var answer = MessageBox.Show(this,
            "İşlemci sıcaklığını okumak için iki şey gerekir:\n\n" +
            "1. PawnIO sürücüsü. Bunu pawnio.eu adresinden kendin kurman gerekir.\n" +
            "2. Yönetici izni. Program şimdi yönetici olarak yeniden açılır ve bundan sonra her açılışta izin ister.\n\n" +
            "Bazı oyunların hile korumaları bu tür sürücülerden rahatsız olabilir.\n\nDevam edilsin mi?",
            "İşlemci sıcaklığı", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes || !app.EnableCpuTemp()) SetQuietly(CpuTempOn, false);
        else if (!app.IsExiting) { ApplyStartup(settings.Current.StartWithWindows); LoadSettings(); }
    }

    void OnStartup(object sender, RoutedEventArgs e) { if (!loading) ApplyStartup(StartupOn.IsChecked == true); }

    void ApplyStartup(bool enabled)
    {
        var problem = AutoStart.Apply(enabled, settings.Current.CpuTempEnabled && Elevation.IsAdmin);
        StartupProblem.Text = problem ?? "";
        if (problem is null) settings.Update(s => s with { StartWithWindows = enabled });
        else SetQuietly(StartupOn, settings.Current.StartWithWindows);
    }
}
