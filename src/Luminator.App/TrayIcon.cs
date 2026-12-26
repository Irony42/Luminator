using System.Windows;
using Luminator.Core.Effects;
using Forms = System.Windows.Forms;

namespace Luminator.App;

/// <summary>The icon near the clock: left click opens the window, right click opens the menu.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon icon;
    private readonly Dictionary<string, Forms.ToolStripMenuItem> effects = [];
    private readonly Forms.ToolStripMenuItem pause, timer, stopTimer;
    private string text = "Luminator", timeLeft = "";

    public TrayIcon(Action<EffectInfo> choose, Action togglePause, Action<TimeSpan?> setTimer, Action openWindow, Action quit)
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
        timer = new Forms.ToolStripMenuItem("Minuteur");
        foreach (int minutes in new[] { 5, 10, 15, 25, 45, 60 })
            timer.DropDownItems.Add($"{minutes} minutes", null, (_, _) => setTimer(TimeSpan.FromMinutes(minutes)));
        stopTimer = new Forms.ToolStripMenuItem("Arrêter le minuteur", null, (_, _) => setTimer(null)) { Enabled = false };
        timer.DropDownItems.Add(new Forms.ToolStripSeparator());
        timer.DropDownItems.Add(stopTimer);
        menu.Items.Add(timer);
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
        text = paused ? "Luminator, en pause" : $"Luminator, {current.Name}";
        icon.Text = text + timeLeft;
    }

    /// <param name="remaining">Time left, or null without a timer.</param>
    /// <param name="canStop">Also true while the keyboard flashes at the end.</param>
    public void UpdateTimer(TimeSpan? remaining, bool canStop)
    {
        stopTimer.Enabled = canStop;
        string left = remaining is { } time ? $", encore {Math.Max(1, Math.Ceiling(time.TotalMinutes))} min" : "";
        if (left == timeLeft) return;
        timeLeft = left;
        icon.Text = text + left;
        timer.Text = "Minuteur" + left;
    }

    public void SayTimerOver(TimeSpan duration) =>
        icon.ShowBalloonTip(10000, "Minuteur terminé", $"Les {duration.TotalMinutes:0} minutes sont écoulées.".Replace("Les 1 minutes sont écoulées", "La minute est écoulée"), Forms.ToolTipIcon.None);

    public void SayStillRunning() =>
        icon.ShowBalloonTip(6000, "Luminator continue", "Le clavier reste éclairé. Clique sur l’icône pour changer d’effet ou quitter.", Forms.ToolTipIcon.None);

    public void Dispose()
    {
        icon.Visible = false;
        icon.ContextMenuStrip?.Dispose();
        icon.Dispose();
    }
}
