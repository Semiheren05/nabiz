using Forms = System.Windows.Forms;

namespace Nabiz.App.Shell;

/// <summary>Saatin yanındaki simge, menüsü ve bildirimler.</summary>
sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon icon;

    public TrayIcon(Action open, Action toggleOverlay, Action exit)
    {
        using var stream = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/nabiz.ico")).Stream;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Aç", null, (_, _) => open());
        menu.Items.Add("Göstergeyi göster/gizle", null, (_, _) => toggleOverlay());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => exit());
        icon = new() { Icon = new(stream), Text = "Nabız", ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };
    }

    public void Notify(string text) => icon.ShowBalloonTip(5000, "Nabız", text, Forms.ToolTipIcon.Warning);

    public void Dispose()
    {
        icon.Visible = false;
        icon.ContextMenuStrip?.Dispose();
        icon.Dispose();
    }
}
