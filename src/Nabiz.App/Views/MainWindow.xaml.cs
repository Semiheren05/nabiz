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

sealed record Graph(string Title, IReadOnlyList<double?> Values, double Maximum, Brush Stroke);
sealed record ProgramRow(string Name, string Cpu, string Ram, string Gpu, Brush Dot, Brush CpuInk, Brush RamInk, Brush GpuInk);
sealed record ChooserItem(RadioButton Button, Dial Dial, TextBlock Value);
sealed record RingItem(Dial Dial, TextBlock Value, FrameworkElement Root);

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
    string? shownReport, openGraph;
    readonly Dictionary<string, RingItem> rings = [];
    readonly Dictionary<SortKey, ChooserItem> choosers = [];
    readonly Dictionary<SortKey, (string Color, IReadOnlyList<Brush> Shades)> shades = [];
    bool introPlayed;
    DateTimeOffset? lastBeat;
    SortKey sort = SortKey.Cpu;
    CancellationTokenSource? speedTest;

    internal MainWindow(App app, MonitorService monitor, GameService games, SettingsService settings)
    {
        (this.app, this.monitor, this.games, this.settings) = (app, monitor, games, settings);
        InitializeComponent();
        AddChooser(SortKey.Cpu, "İşlemci", "Cpu");
        AddChooser(SortKey.Ram, "RAM", "Ink");
        AddChooser(SortKey.Gpu, "Ekran kartı", "Gpu");
        foreach (var t in Theme.All) AddTheme(t);
        programTimer.Tick += (_, _) => ReadPrograms();
        IsVisibleChanged += (_, _) => { UpdateProgramTimer(); if (IsVisible && reportsStale) LoadReports(); Render(); };
        StateChanged += (_, _) => { FitMaximized(); UpdateProgramTimer(); Render(); };
        LoadSettings();
        ShowSpeed();
        LoadReports();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ColorCaption();
    }

    void ColorCaption()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == 0) return;
        var dark = ThemeResources.Current is { Light: true } ? 0 : 1;
        Native.DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
        // Pencerenin ince kenar çizgisi temayla aynı (Windows 11); sıra mavi, yeşil, kırmızı.
        var c = ((SolidColorBrush)Ui.Brush("Track")).Color;
        var edge = c.B << 16 | c.G << 8 | c.R;
        Native.DwmSetWindowAttribute(handle, 34, ref edge, sizeof(int));
    }

    /// <summary>Büyütülen pencere ekranın dışına taşar; taşan kısım kadar içeri alınır.</summary>
    void FitMaximized()
    {
        var max = WindowState == WindowState.Maximized;
        Root.Margin = new(max ? 8 : 0);
        MaximizeButton.Content = max ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = max ? "Önceki boyut" : "Büyüt";
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, max ? "Önceki boyut" : "Büyüt");
    }

    double listScale = 1;

    void OnRootSize(object sender, SizeChangedEventArgs e) => FitPages();

    /// <summary>Kadranlı sayfalar pencereyi doldurur; yazı ağırlıklı sayfalar daha az büyür ki satırlar devleşmesin.</summary>
    void FitPages()
    {
        const double railWidth = 82, topBar = 46;
        var (w, h) = (Root.ActualWidth, Root.ActualHeight - topBar - 4);
        var railScale = PageScale.For(w - railWidth - 20, h, 1.3);
        if (Tabs.Template.FindName("Rail", Tabs) is FrameworkElement rail) Zoom(rail, railScale);
        TopBar.Margin = new(railWidth * railScale + 16, 0, 6, 0);
        w -= railWidth * railScale + 20;
        listScale = PageScale.For(w, h, 1.35);
        foreach (TabItem tab in Tabs.Items)
            Zoom((FrameworkElement)tab.Content, tab == ProgramsTab || tab == SettingsTab ? listScale : PageScale.For(w, h, tab == GamesTab ? 1.8 : 2));
        if (ProgramsTab.IsSelected) ShowPrograms();
    }

    static void Zoom(FrameworkElement page, double scale)
    {
        if (page.LayoutTransform is ScaleTransform old && old.ScaleX == scale) return;
        page.LayoutTransform = new ScaleTransform(scale, scale);
    }

    void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void OnMaximize(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void OnCloseButton(object sender, RoutedEventArgs e) => Close();

    public void OnThemeChanged()
    {
        ColorCaption();
        foreach (var (key, (color, _)) in shades.ToList()) shades[key] = (color, Ui.Shades(color, Slices));
        ThemeResources.Redraw(this);
        Pulse.Recolor(PulseBrush());
        ShowDials(settings.Current.SpeedDownMbps, settings.Current.SpeedUpMbps);
        ShowReport();
        ShowPrograms();
        Render();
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
        Beat(d);
        if (Tabs.SelectedIndex == 0) RenderGeneral(d);
        else if (Tabs.SelectedIndex == 1) RenderConnection(d);
        else if (ProgramsTab.IsSelected) RenderChoosers(d.Hardware);
        else if (GamesTab.IsSelected) RenderGames();
        else if (SettingsTab.IsSelected) RenderPreview();
    }

    /// <summary>Her yeni ping ölçümü üst çubukta bir atış olur.</summary>
    void Beat(Snapshot d)
    {
        if (d.Ping is not { } ping || ping.Time == lastBeat) return;
        lastBeat = ping.Time;
        Pulse.Push(d.InternetMs is { } ms ? Gauge.Ping(ms, settings.Current.Ping) : 1, PulseBrush(), flow: games.Current is null);
    }

    Brush PulseBrush() => Ui.Brush(Status.Of(monitor.Current.Diagnosis, monitor.Current.Hardware, settings.Current, null).Level switch
        { Level.Red => "Bad", Level.Yellow => "Warn", _ => "Net" });

    void RenderGeneral(Snapshot d)
    {
        var (s, h) = (settings.Current, d.Hardware);
        var status = Status.Of(d.Diagnosis, h, s, monitor.LagEvents.FirstOrDefault());
        Headline.Text = status.Headline;
        Headline.Foreground = Ui.Brush(status.Level switch { Level.Red => "Bad", Level.Yellow => "Warn", _ => "Ink" });
        HeadlineDetail.Text = status.Detail;

        var pulse = monitor.HistoryOf(GraphMetric.Ping).TakeLast(40).Select(v => v is null ? 1 : Gauge.Ping(v, s.Ping)).ToList();
        if (d.InternetMs is { } ms) NetDial.Set(Gauge.Ping(ms, s.Ping), Ui.OwnBrush("Net", ms, s.Ping), ms < 1 ? "<1" : $"{ms:0}", "ms", "İnternet", Ui.Brush("Net"), pulse: pulse);
        else if (d.Ping is null) NetDial.Set(0, Ui.Brush("Net"), "…", "", "İnternet");
        else NetDial.Set(1, Ui.Brush("Bad"), "yok", d.Ping.AdapterConnected ? "cevap" : "ağ", "İnternet", Ui.Brush("Net"));

        Chip(GpuButton, GpuDial, h?.GpuTemp, h?.GpuLoad, "Gpu", "Ekran kartı", s.GpuTemp);
        Chip(CpuButton, CpuDial, h?.CpuTemp, h?.CpuLoad, "Cpu", "İşlemci", s.CpuTemp);

        var seen = new HashSet<string>();
        void Ring(string name, string value, double? fraction, bool nearFull = false)
        {
            seen.Add(name);
            if (!rings.TryGetValue(name, out var item)) rings[name] = item = AddRing(name, fraction.HasValue);
            item.Value.Text = value;
            if (fraction is { } f) item.Dial.Set(f, Ui.Brush(nearFull ? "Warn" : "Ink"));
        }
        if (h is { RamUsedGb: { } ram, RamTotalGb: { } ramAll }) Ring("RAM", $"{ram:0} / {ramAll:0} GB", Gauge.Fraction(ram, ramAll), ram >= 0.9 * ramAll);
        if (h is { GpuMemUsedMb: { } mem, GpuMemTotalMb: { } memAll }) Ring("Kart belleği", $"{mem / 1024:0.0} / {memAll / 1024:0} GB", Gauge.Fraction(mem, memAll), mem >= 0.9 * memAll);
        foreach (var (name, used) in d.DiskUsedPercent) Ring($"Disk {name.TrimEnd('\\', ':')}", $"%{used:0} dolu", Gauge.Fraction(used, 100), used >= 90);
        if (d is { DownMbps: { } down, UpMbps: { } up }) Ring("Trafik", $"↓ {Ui.Speed(down)}\n↑ {Ui.Speed(up)}", null);
        foreach (var gone in rings.Keys.Where(k => !seen.Contains(k)).ToList()) { Rings.Children.Remove(rings[gone].Root); rings.Remove(gone); }

        RenderGraphs(s);
        if (introPlayed || h is null || d.Ping is null) return;
        introPlayed = true;
        foreach (var dial in rings.Values.Select(r => r.Dial).Concat([GpuDial, NetDial, CpuDial])) dial.PlayIntro();
    }

    /// <summary>Dış halka sıcaklık, iç halka doluluk. Sıcaklık okunamıyorsa tek halka doluluğu gösterir.</summary>
    static void Chip(Button button, Dial dial, double? temp, double? load, string own, string label, Threshold limit)
    {
        button.Visibility = temp is null && load is null ? Visibility.Hidden : Visibility.Visible;
        if (temp is { } t) dial.Set(Gauge.Fraction(t, 100), Ui.OwnBrush(own, t, limit), $"{t:0}°", load is { } l ? $"%{l:0} dolu" : "", label, Ui.Brush(own), load is null ? null : Gauge.Fraction(load, 100));
        else if (load is { } only) dial.Set(Gauge.Fraction(only, 100), Ui.Brush(own), $"%{only:0}", "dolu", label);
    }

    RingItem AddRing(string name, bool withRing)
    {
        var dial = new Dial { Kind = DialKind.Ring, Width = 52, Height = 52, Margin = new(0, 0, 12, 0), Visibility = withRing ? Visibility.Visible : Visibility.Collapsed };
        var value = new TextBlock { FontSize = 13 };
        value.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = name, FontSize = 16 }, value } };
        var root = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(12, 4, 20, 10), Children = { dial, words } };
        Rings.Children.Add(root);
        return new(dial, value, root);
    }

    void OnDial(object sender, RoutedEventArgs e)
    {
        var tag = (string)((Button)sender).Tag;
        openGraph = openGraph == tag ? null : tag;
        RenderGraphs(settings.Current);
    }

    void RenderGraphs(AppSettings s)
    {
        GraphPanel.Visibility = openGraph is null ? Visibility.Collapsed : Visibility.Visible;
        GraphHint.Visibility = openGraph is null ? Visibility.Visible : Visibility.Collapsed;
        if (openGraph is null) return;
        Graph Of(string title, GraphMetric metric, string color) => new(title, monitor.HistoryOf(metric), 100, Ui.Brush(color));
        var ping = Of("Gecikme", GraphMetric.Ping, "Net");
        Graph[] graphs = openGraph switch
        {
            "gpu" => [Of("Ekran kartı sıcaklığı", GraphMetric.GpuTemp, "Gpu"), Of("Ekran kartı doluluğu", GraphMetric.GpuLoad, "Ink")],
            "cpu" => [Of("İşlemci sıcaklığı", GraphMetric.CpuTemp, "Cpu"), Of("İşlemci doluluğu", GraphMetric.CpuLoad, "Ink")],
            _ => [ping with { Maximum = Math.Max(s.Ping.Red, ping.Values.Max() ?? 0) }],
        };
        Graphs.ItemsSource = graphs.Where(g => g.Values.Any(v => v.HasValue)).ToList();
    }
    void RenderConnection(Snapshot d)
    {
        VerdictText.Text = d.Diagnosis.Text;
        VerdictText.Foreground = Ui.Brush(d.Diagnosis.Verdict switch
        {
            Verdict.Good => "Ink", Verdict.Measuring => "Muted", _ => "Bad",
        });
        RenderPath(d.Diagnosis);
        LinkText.Text = string.Join('\n', new[] { Describe("Modem", d.Diagnosis.Gateway), Describe("İnternet", d.Diagnosis.Internet) }.OfType<string>());

        var events = monitor.LagEvents;
        NoLag.Visibility = events.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var lines = events.Select(e => $"{e.Time:HH:mm:ss}   {e.Text}").ToList();
        // Aynı listeyi her saniye yeniden kurmak kaydırmayı ve ekran okuyucuyu bozar.
        if (LagList.ItemsSource is not List<string> shown || !shown.SequenceEqual(lines)) LagList.ItemsSource = lines;
        var now = DateTimeOffset.Now;
        LagLine.Set(Gauge.Marks(events.Select(e => e.Time), now.AddHours(-1), now));
    }

    /// <summary>Bilgisayardan internete giden yolda sorunlu parçayı boyar.</summary>
    void RenderPath(Diagnosis d)
    {
        var (home, web) = d.Verdict switch
        {
            Verdict.NoNetwork or Verdict.BadLocal => ("Bad", "Track"),
            Verdict.BadProvider => ("Net", "Bad"),
            Verdict.BadTrafficHeavy or Verdict.BadUnknownSource => ("Warn", "Warn"),
            Verdict.Measuring => ("Track", "Track"),
            _ => ("Net", "Net"),
        };
        (HomeLine.Fill, WebLine.Fill) = (Ui.Brush(home), Ui.Brush(web));
        Link(GatewayDial, d.Gateway, "Modem", home);
        Link(WebDial, d.Internet, "İnternet", web);
    }

    /// <summary>Kadran, yolun o parçasıyla aynı renktedir.</summary>
    void Link(Dial dial, LinkStats? stats, string label, string color)
    {
        var brush = Ui.Brush(color == "Track" ? "Muted" : color);
        if (stats is null) dial.Set(0, brush, "…", "", label);
        else if (stats.MedianMs is { } ms) dial.Set(Gauge.Ping(ms, settings.Current.Ping), brush, ms < 1 ? "<1" : $"{ms:0}", "ms", label);
        else dial.Set(1, brush, "yok", "cevap", label);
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
        SpeedText.Text = "Bağlanıyor…";
        double? liveDown = null, liveUp = null;
        ShowDials(null, null);
        monitor.PauseDetective = true;
        var running = true;
        try
        {
            var progress = new Progress<(bool Upload, double Mbps)>(v =>
            {
                if (!running) return;
                if (v.Upload) liveUp = v.Mbps; else liveDown = v.Mbps;
                SpeedText.Text = v.Upload ? "Yükleme ölçülüyor…" : "İndirme ölçülüyor…";
                ShowDials(liveDown, liveUp);
            });
            var (down, up) = await new SpeedTest().RunAsync(progress, cancel.Token);
            running = false;
            if (down is null || up is null) { ShowSpeed(); SpeedText.Text = "Test yapılamadı"; }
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

    void ShowSpeed()
    {
        var s = settings.Current;
        SpeedText.Text = s is { SpeedDownMbps: not null, SpeedUpMbps: not null } ? "Son sonuç" : "Henüz test yapılmadı";
        ShowDials(s.SpeedDownMbps, s.SpeedUpMbps);
    }

    /// <summary>İki kadran aynı ölçeği kullanır; yan yana karşılaştırılabilsin.</summary>
    void ShowDials(double? down, double? up)
    {
        var max = Gauge.SpeedMax(down is null ? up : up is null ? down : Math.Max(down.Value, up.Value));
        void One(Dial dial, double? v, string color, string label)
            => dial.Set(Gauge.Fraction(v, max), Ui.Brush(color), v is { } x ? x < 10 ? $"{x:0.0}" : $"{x:0}" : "–", "Mb/s", label);
        One(DownDial, down, "Net", "İndirme");
        One(UpDial, up, "Cpu", "Yükleme");
    }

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
            if (result.Count > 0 || reader.Guard is not null) processes = result;
            ShowGuard(reader.Guard);
            ShowPrograms();
        }
        catch (Exception e) { Log.Error("programlar", e); }
        finally { readingProcesses = false; }
    }

    const int Slices = 5;

    /// <summary>Hile koruması açıkken liste boşaltılır ve nedeni yazılır.</summary>
    void ShowGuard(string? guard)
    {
        ProgramArea.Visibility = guard is null ? Visibility.Visible : Visibility.Collapsed;
        ProgramsNote.Text = guard is null ? "Gri dilim ve noktalar diğer programlardır."
            : $"{GuardName(guard)} açık olduğu için Nabız öteki programlara bakmıyor. Kapatınca liste geri gelir.";
    }

    static string GuardName(string exe) => exe.StartsWith("faceit", StringComparison.OrdinalIgnoreCase) ? "FACEIT" : "Riot Vanguard";

    void AddChooser(SortKey key, string name, string color)
    {
        var dial = new Dial { Kind = DialKind.Ring, Width = 46, Height = 46, Margin = new(0, 0, 12, 0) };
        var value = new TextBlock { FontSize = 13 };
        value.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var title = new TextBlock { Text = name, FontSize = 16 };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, value } };
        var button = new RadioButton
        {
            Style = (Style)Resources["Chooser"], IsChecked = key == sort, GroupName = "sort",
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { dial, words } },
        };
        System.Windows.Automation.AutomationProperties.SetName(button, name);
        button.Checked += (_, _) => { sort = key; ShowPrograms(); };
        choosers[key] = new(button, dial, value);
        shades[key] = (color, Ui.Shades(color, Slices));
        Choosers.Children.Add(button);
    }

    void RenderChoosers(HardwareReading? h)
    {
        void One(SortKey key, double? used, double? all, string color, string text)
        {
            var c = choosers[key];
            c.Dial.Set(Gauge.Fraction(used, all), Ui.Brush(color));
            c.Value.Text = used is null ? "Okunamadı" : text;
        }
        One(SortKey.Cpu, h?.CpuLoad, 100, "Cpu", $"%{h?.CpuLoad:0} dolu");
        One(SortKey.Ram, h?.RamUsedGb, h?.RamTotalGb, "Ink", $"{h?.RamUsedGb:0} / {h?.RamTotalGb:0} GB");
        One(SortKey.Gpu, h?.GpuLoad, 100, "Gpu", $"%{h?.GpuLoad:0} dolu");
    }

    void ShowPrograms()
    {
        if (processes.Count == 0) return;
        var h = monitor.Current.Hardware;
        RenderChoosers(h);
        var top = ProcessGrouping.Top(processes, sort, PageScale.Rows(Root.ActualHeight - 50, listScale));
        var colors = shades[sort].Shades;
        var (ink, muted) = (Ui.Brush("Ink"), Ui.Brush("Muted"));
        static string Percent(double v) => v is > 0 and < 10 ? $"%{v:0.0}" : $"%{v:0}";
        static string Memory(double mb) => mb >= 1024 ? $"{mb / 1024:0.0} GB" : $"{mb:0} MB";
        double Value(ProcessUsage p) => sort switch { SortKey.Ram => p.RamMb, SortKey.Gpu => p.GpuPercent ?? 0, _ => p.CpuPercent };

        Programs.ItemsSource = top.Select((p, i) => new ProgramRow(p.Name, Percent(p.CpuPercent), Memory(p.RamMb), p.GpuPercent is { } g ? Percent(g) : "",
            i < Slices ? colors[i] : muted, sort == SortKey.Cpu ? ink : muted, sort == SortKey.Ram ? ink : muted, sort == SortKey.Gpu ? ink : muted)).ToList();

        var (used, capacity) = sort switch
        {
            SortKey.Ram => (h?.RamUsedGb * 1024, (h?.RamTotalGb ?? 0) * 1024),
            SortKey.Gpu => (h?.GpuLoad, 100.0),
            _ => (h?.CpuLoad, 100.0),
        };
        var shares = Shares.Of(top.Select(p => (p.Name, Value(p))), used, capacity, Slices);
        var segments = new List<Segment>();
        double at = 0;
        for (var i = 0; i < shares.Count; at += shares[i++]) segments.Add(new(at, at + shares[i], i == shares.Count - 1 ? muted : colors[i]));
        var (big, small) = used is null ? ("?", "okunamadı") : sort == SortKey.Ram ? ($"{h!.RamUsedGb:0} GB", $"{h.RamTotalGb:0} GB içinden") : ($"%{used:0}", "dolu");
        ProgramRing.Set(segments, [new(big, 42, ink, 94, 130), new(small, 14, muted, 124, 130)], $"{big} {small}");
    }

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
        : AntiCheat.IsGuard(exe) ? $"{GuardName(exe)} açık olduğu için FPS ölçümü durduruldu. Kapatınca kendiliğinden devam eder."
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

    void OnReportSelected(object sender, SelectionChangedEventArgs e) => ShowReport();

    void ShowReport()
    {
        if (Reports.SelectedItem is not ReportRow { Report: var r }) return;
        ReportTitle.Text = r.Game;
        ReportWhen.Text = $"{r.Start.LocalDateTime:d MMMM HH:mm}, {Ui.Duration(r.PlayedSeconds)} oynandı";
        var facts = new List<string>();
        var s = settings.Current;
        // FPS'in üst sınırı yok; ekranın gösterebildiği kadarı tam halkadır.
        var hz = Native.RefreshRate();
        ReportFps.Set(Gauge.Fraction(r.AverageFps, hz), Ui.Brush("Net"), r.AverageFps is { } a ? $"{a:0}" : "?", r.LowFps is { } low ? $"en kötü {low:0}" : "", "Ortalama FPS",
            innerValue: r.LowFps is null ? null : Gauge.Fraction(r.LowFps, hz));
        var (ink, muted, bad) = (Ui.Brush("Ink"), Ui.Brush("Muted"), Ui.Brush("Bad"));
        const double half = 0.008;
        ReportHitches.Set([.. r.HitchMarks().Select(m => new Segment(Math.Clamp(m - half, 0, 1 - 2 * half), Math.Clamp(m + half, 2 * half, 1), bad))],
            [new($"{r.HitchCount}", 46, r.HitchCount == 0 ? Ui.Brush("Net") : ink, 92), new("takılma", 15, muted, 125), new("Oyun boyunca", 17, ink, 181, 130)], $"Oyun boyunca {r.HitchCount} takılma");
        void Heat(Dial dial, double? temp, string own, string label, Threshold limit)
        {
            dial.Visibility = temp is null ? Visibility.Collapsed : Visibility.Visible;
            if (temp is { } v) dial.Set(Gauge.Fraction(v, 100), Ui.OwnBrush(own, v, limit), $"{v:0}°", "en çok", label, Ui.Brush(own));
        }
        Heat(ReportGpu, r.MaxGpuTemp, "Gpu", "Ekran kartı", s.GpuTemp);
        Heat(ReportCpu, r.MaxCpuTemp, "Cpu", "İşlemci", s.CpuTemp);
        if (r.DropCount > 0) facts.Add($"{r.DropCount} FPS düşüşü");
        if (r.NetworkEvents.Count > 0) facts.Add($"{r.NetworkEvents.Count} bağlantı sorunu");
        ReportSummary.Text = string.Join(", ", facts);
        ReportSummary.Visibility = facts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ReportCompare.Text = r.CompareWith(Reports.Items.OfType<ReportRow>().Select(x => x.Report)) ?? "";
        ReportCompare.Visibility = ReportCompare.Text == "" ? Visibility.Collapsed : Visibility.Visible;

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
        ScaleSlider.Value = s.OverlayScale;
        ScaleText.Text = $"%{s.OverlayScale * 100:0}";
        StyleBox.SelectedIndex = AppSettings.OverlayStyles.ToList().IndexOf(s.OverlayStyle);
        foreach (RadioButton b in ThemeChoices.Children) b.IsChecked = (string)b.Tag == s.Theme;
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
        RenderPreview();
    }

    /// <summary>Göstergenin kendisi, gerçek değerlerle. Oyun yokken FPS'in yerini göstermek için örnek sayı kullanılır.</summary>
    void RenderPreview()
    {
        if (!Showing || !SettingsTab.IsSelected) return;
        var s = settings.Current;
        var game = games.Current;
        var sample = game?.Fps is null && s.FpsEnabled && (s.OverlayItems.Contains("fps") || s.BottleneckLine);
        Preview.Render(monitor.Current, sample ? new GameSnapshot("", 144, "Seni ekran kartı sınırlıyor") : game, s);
        ShowLimitDials(s, monitor.Current);
        PreviewBox.Opacity = s.OverlayVisible ? 1 : 0.35;
        PreviewNote.Text = !s.OverlayVisible ? "Gösterge şu an kapalı." : sample ? "Göstergenin oyundaki görünümü. FPS satırı örnektir." : "Göstergenin oyundaki görünümü.";
        if (OverlayView.RingOrder(monitor.Current, s) is { Length: > 0 } order) PreviewNote.Text += $" Halkalar dıştan içe: {order}.";
    }

    /// <summary>Sarı ve kırmızı bölgeler ile değerin şu an nerede olduğu.</summary>
    void ShowLimitDials(AppSettings s, Snapshot d)
    {
        void One(SegmentDial dial, double? now, string own, Threshold t, double max, string unit, string label)
        {
            var (warn, bad) = (Ui.Brush("Warn"), Ui.Brush("Bad"));
            var (y, r) = (Gauge.Fraction(t.Yellow, max), Gauge.Fraction(t.Red, max));
            var at = Gauge.Fraction(now, max);
            var segments = new List<Segment> { new(y, r, warn), new(r, 1, bad) };
            if (now is not null) segments.Add(new(Math.Max(0, at - 0.012), Math.Min(1, at + 0.012), Ui.Brush("Ink")));
            var (big, small) = now is { } v ? ($"{v:0}{unit}", "şu an") : ("–", "okunmuyor");
            dial.Set(segments, [new(big, 38, now is { } n ? Ui.OwnBrush(own, n, t) : Ui.Brush("Muted"), 92), new(small, 15, Ui.Brush("Muted"), 125), new(label, 17, Ui.Brush("Ink"), 181, 130)],
                $"{label}: {small} {big}, sarı {t.Yellow:0}{unit}, kırmızı {t.Red:0}{unit}");
        }
        One(PingLimit, d.InternetMs, "Net", s.Ping, s.Ping.Red / Gauge.PingRedAt, " ms", "Gecikme");
        One(CpuLimit, d.Hardware?.CpuTemp, "Cpu", s.CpuTemp, Math.Max(100, s.CpuTemp.Red * 1.1), "°", "İşlemci");
        One(GpuLimit, d.Hardware?.GpuTemp, "Gpu", s.GpuTemp, Math.Max(100, s.GpuTemp.Red * 1.1), "°", "Ekran kartı");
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

    void OnScale(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!loading && IsLoaded) settings.Update(s => s with { OverlayScale = Math.Round(e.NewValue, 2) });
    }

    void OnStyle(object sender, SelectionChangedEventArgs e)
    {
        if (!loading && IsLoaded) settings.Update(s => s with { OverlayStyle = AppSettings.OverlayStyles[Math.Max(0, StyleBox.SelectedIndex)] });
    }

    /// <summary>Temanın zemini ve üç ölçüm rengiyle küçük bir örnek.</summary>
    void AddTheme(Theme t)
    {
        System.Windows.Shapes.Ellipse Dot(string color) => new() { Width = 8, Height = 8, Margin = new(1.5, 0, 1.5, 0), Fill = ThemeResources.BrushOf(color) };
        var swatch = new Border
        {
            Width = 48, Height = 28, CornerRadius = new(14), BorderThickness = new(1.5), Margin = new(0, 0, 10, 0),
            Background = ThemeResources.BrushOf(t.Back), BorderBrush = ThemeResources.BrushOf(t.Muted),
            Child = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { Dot(t.Net), Dot(t.Gpu), Dot(t.Cpu) } },
        };
        var name = new TextBlock { Text = t.Name, VerticalAlignment = VerticalAlignment.Center };
        name.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        var button = new RadioButton
        {
            Style = (Style)Resources["Chooser"], GroupName = "tema", Tag = t.Key,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { swatch, name } },
        };
        System.Windows.Automation.AutomationProperties.SetName(button, t.Name);
        button.Checked += (_, _) => { if (!loading) settings.Update(s => s with { Theme = t.Key }); };
        ThemeChoices.Children.Add(button);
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
