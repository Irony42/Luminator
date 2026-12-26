using System.Windows;
using Luminator.Core.Effects;
using Forms = System.Windows.Forms;

namespace Luminator.App;

/// <summary>The icon near the clock: left click opens the window, right click opens the menu.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon icon;
    private readonly Dictionary<string, Forms.ToolStripMenuItem> effects = [];
    private readonly Forms.ToolStripMenuItem pause;

    public TrayIcon(Action<EffectInfo> choose, Action togglePause, Action openWindow, Action quit)
    {
        var menu = new Forms.ContextMenuStrip();
        foreach (var info in EffectCatalog.All)
        {
            effects[info.Id] = new Forms.ToolStripMenuItem(info.Name, null, (_, _) => choose(info));
            menu.Items.Add(effects[info.Id]);
        }
        menu.Items.Add(new Forms.ToolStripSeparator());
        pause = new Forms.ToolStripMenuItem("Pause (rendre la main à Synapse)", null, (_, _) => togglePause());
        menu.Items.Add(pause);
        menu.Items.Add("Réglages…", null, (_, _) => openWindow());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quitter", null, (_, _) => quit());

        using var image = Application.GetResourceStream(new Uri("Assets/luminator.ico", UriKind.Relative)).Stream;
        icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(image, Forms.SystemInformation.SmallIconSize),
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) openWindow(); };
        icon.BalloonTipClicked += (_, _) => openWindow();
    }

    public void Update(EffectInfo current, bool paused)
    {
        foreach (var (id, item) in effects) item.Checked = id == current.Id && !paused;
        pause.Checked = paused;
        icon.Text = paused ? "Luminator, en pause" : $"Luminator, {current.Name}";
    }

    public void SayStillRunning() =>
        icon.ShowBalloonTip(6000, "Luminator continue", "Le clavier reste éclairé. Clique sur l’icône pour changer d’effet ou quitter.", Forms.ToolTipIcon.None);

    public void Dispose()
    {
        icon.Visible = false;
        icon.ContextMenuStrip?.Dispose();
        icon.Dispose();
    }
}
