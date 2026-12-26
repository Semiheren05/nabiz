using Forms = System.Windows.Forms;

namespace Nabiz.App.Shell;

/// <summary>Saatin yanındaki simge, menüsü ve bildirimler.</summary>
sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon icon;
    Action? onClick;

    public TrayIcon(Action open, Action toggleOverlay, Action exit)
    {
        using var stream = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/nabiz.ico")).Stream;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Aç", null, (_, _) => open());
        menu.Items.Add("Göstergeyi göster/gizle", null, (_, _) => toggleOverlay());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => exit());
        icon = new() { Icon = new(stream), Text = "Nabız", ContextMenuStrip = menu, Visible = true };
        icon.BalloonTipClicked += (_, _) => onClick?.Invoke();
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };
    }

    /// <summary>onClick verilirse bildirim uyarı değil bilgi olarak gösterilir.</summary>
    public void Notify(string text, Action? onClick = null)
    {
        this.onClick = onClick;
        icon.ShowBalloonTip(5000, "Nabız", text, onClick is null ? Forms.ToolTipIcon.Warning : Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.ContextMenuStrip?.Dispose();
        icon.Dispose();
    }
}
