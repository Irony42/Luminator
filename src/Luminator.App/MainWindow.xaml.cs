using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Luminator.App.Controls;
using Luminator.App.Drawing;
using Luminator.Core.Effects;
using Luminator.Core.Engine;
using Luminator.Core.Keyboard;
using Key = Luminator.Core.Keyboard.Key;
using Rotation = Luminator.Core.Effects.Rotation;
using Vector = System.Windows.Vector;

namespace Luminator.App;

/// <summary>The live keyboard lights the whole window: the room behind, the controls, and the ribbon of themes.</summary>
public partial class MainWindow : Window
{
    /// <summary>From this width on, the themes make a ribbon. Below, their names would not fit.</summary>
    internal const double WideWindow = 1160;

    private sealed record Theme(EffectInfo Info, FrameComposer Composer, LightWall Wall, RadioButton Button);

    private readonly App app;
    private readonly List<Theme> themes = [];
    private readonly DispatcherTimer timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch watch = Stopwatch.StartNew();
    private readonly Vector3[] frame = new Vector3[KeyLayout.Keys.Count], shown = new Vector3[KeyLayout.Keys.Count], before = new Vector3[KeyLayout.Keys.Count];
    private readonly Vector3[] row = new Vector3[LightRow.Count];
    private readonly float[] spectrum = new float[EffectCatalog.SpectrumSize];
    private readonly Key[] typed = [.. KeyLayout.Keys.Where(k => k.Row is > 1 and < 5 && k.X < 15 && k.Legend.Length == 1)];
    private readonly WriteableBitmap nameLight = new(KeyField.Columns, KeyField.Rows, 96, 96, PixelFormats.Bgr32, null);
    private readonly uint[] namePixels = new uint[KeyField.Columns * KeyField.Rows];
    private Vector3 accent = new(150, 150, 160);
    private (string Effect, bool Live) source;
    private double lastTick, nextKey, problemUntil, fade = 1;
    private float power = 1;
    private bool loading, evenTick, roomQueued;
    private int shownMinutes, shownRotation;

    public MainWindow(App app)
    {
        this.app = app;
        InitializeComponent();
        EffectName.Foreground = new ImageBrush(nameLight) { Stretch = Stretch.Fill, Viewport = new Rect(-0.1, -0.2, 1.2, 1.4) }; // wider than the name: its edges fade out
        SpeedText.Foreground = LightText.Foreground = TimerText.Foreground = Lit;
        foreach (var group in EffectCatalog.All.GroupBy(e => e.Reactive))
        {
            Shelf.Children.Add(new TextBlock { Text = group.Key ? "Réactifs" : "Classiques", Style = (Style)Resources["Heading"] });
            foreach (var info in group) AddTheme(info);
        }

        app.Changed += ShowCurrent;
        timer.Tick += (_, _) => Animate();
        IsVisibleChanged += (_, _) => UpdateTimer();
        StateChanged += (_, _) => { UpdateTimer(); ShowWindowState(); };
        Scroller.SizeChanged += (_, _) => FitWindow();
        Closing += (_, _) => KeepTypedRotation();
        Closed += (_, _) =>
        {
            timer.Stop();
            app.Changed -= ShowCurrent;
            app.OnWindowClosed();
        };

        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        ShowWindowState();
        ShowCurrent();
    }

    /// <summary>Colour of the controls: the strongest light of the moment.</summary>
    public SolidColorBrush Lit { get; } = new();

    private void AddTheme(EffectInfo info)
    {
        var wall = new LightWall(KeyLayout.Keys.Count) { Middle = info.Id == "projections" ? 11 : KeyField.Letters };
        var button = new RadioButton { Style = (Style)Resources["Theme"], Content = wall, Tag = info.Name, GroupName = "effects" };
        AutomationProperties.SetName(button, info.Name);
        button.Checked += (_, _) => { if (!loading) app.Choose(info); };
        button.Click += (_, _) => app.Choose(info); // also when already checked: ends the pause, starts its time again
        var composer = new FrameComposer(info, app.SettingsOf(info)) { FastDay = true };
        composer.Step(3, spectrum); // not the very first, dark frame
        themes.Add(new Theme(info, composer, wall, button));
        Shelf.Children.Add(button);
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void ShowWindowState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        // A maximized window goes past the edges of the screen by the width of its frame.
        var frameSize = SystemParameters.WindowResizeBorderThickness;
        double extra = maximized ? 4 : 0;
        Root.Margin = maximized ? new Thickness(frameSize.Left + extra, frameSize.Top + extra, frameSize.Right + extra, frameSize.Bottom + extra) : default;
        string name = maximized ? "Restaurer" : "Agrandir";
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = name;
        AutomationProperties.SetName(MaximizeButton, name);
    }

    /// <summary>Three columns and a ribbon in a wide window, two columns and rows of themes in a small one.
    /// A very large window shows everything larger.</summary>
    private void FitWindow()
    {
        double zoom = Math.Clamp(Math.Min(Scroller.ActualWidth / 1400, Scroller.ActualHeight / 1000), 1, 2);
        double width = Scroller.ActualWidth / zoom, height = Scroller.ActualHeight / zoom;
        Page.LayoutTransform = new ScaleTransform(zoom, zoom);
        Page.MinHeight = zoom > 1 ? Math.Floor(height) - 1 : height; // rounded up, it would show a scroll bar
        foreach (var theme in themes) theme.Wall.Zoom = zoom;
        Board.Zoom = zoom;
        bool wide = width >= WideWindow;
        double widest = Math.Clamp(height * 1.45, 1240, 2000), side = wide ? Math.Max(48, (width - widest) / 2) : 32;
        Board.Widest = widest;
        Board.InvalidateMeasure();
        Board.InvalidateArrange();
        Desk.Margin = new Thickness(side, wide ? 20 : 12, side, 0);
        Shelf.Margin = new Thickness(side, wide ? 24 : 18, side, 16);

        Gutter.Width = new GridLength(wide ? 48 : 34);
        LastGutter.Width = new GridLength(wide ? 48 : 0);
        AboutColumn.Width = new GridLength(wide ? 1.15 : 1, GridUnitType.Star);
        MiddleColumn.Width = new GridLength(wide ? 0.9 : 1.15, GridUnitType.Star);
        MiddleColumn.MinWidth = wide ? 0 : 352;
        LastColumn.Width = wide ? new GridLength(1.05, GridUnitType.Star) : new GridLength(0);
        LastColumn.MinWidth = wide ? 352 : 0;
        Grid.SetColumn(Choices, wide ? 4 : 2);
        Grid.SetRow(Choices, wide ? 0 : 1);
        Choices.Margin = new Thickness(0, wide ? -8 : 14, 0, 0);
        EffectName.FontSize = wide ? 60 : 50;

        Shelf.IsWide = wide;
        Resources["NameHeight"] = new GridLength(wide ? 45 : 42);
        Resources["NameSize"] = wide ? 18.0 : 13.0;
        Resources["ChosenFrame"] = new Thickness(wide ? 0 : 2);
        // The ribbon takes the room left in a tall window.
        Shelf.ThemeHeight = wide ? 45 + Math.Clamp(168 + (height - 850) * 0.5, 130, 380) : 126;
        QueueRoom();
    }

    /// <summary>Once per change of size: the light of the room takes a few milliseconds to work out.</summary>
    private void QueueRoom()
    {
        if (roomQueued) return;
        roomQueued = true;
        Dispatcher.BeginInvoke(PlaceRoom, DispatcherPriority.Loaded);
    }

    private void PlaceRoom()
    {
        roomQueued = false;
        if (Scroller.ActualWidth < 1) return;
        var place = Board.TransformToAncestor(Scroller);
        var down = new Vector(0, Scroller.VerticalOffset + 34);
        Room.Place(new Size(Root.ActualWidth, Math.Max(Root.ActualHeight, Scroller.ExtentHeight + 34)),
            [.. KeyLayout.Keys.Select(k => place.Transform(Board.PlaceOf(k)) + down)]);
        Animate();
    }

    private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        Canvas.SetTop(Room, -Scroller.VerticalOffset);
        if (e.ExtentHeightChange != 0) QueueRoom();
    }

    private void UpdateTimer()
    {
        if (IsVisible && WindowState != WindowState.Minimized) timer.Start(); else timer.Stop();
    }

    private void Animate()
    {
        double now = watch.Elapsed.TotalSeconds, delta = Math.Min(0.1, now - lastTick);
        lastTick = now;

        Equalizer.Simulate(now, spectrum);
        Key? key = null;
        if (now > nextKey) { key = typed[Random.Shared.Next(typed.Length)]; nextKey = now + 0.15 + Random.Shared.NextDouble() * 0.3; }
        evenTick = !evenTick;
        foreach (var theme in themes)
        {
            if (key is not null && (theme.Info.UsesKeys || theme.Composer.Settings.Ripple)) theme.Composer.Press(key);
            theme.Composer.Step(delta, spectrum);
            if (evenTick) theme.Wall.SetColors(theme.Composer.Colors); // 15 pictures a second are enough
        }

        bool live = app.Engine.State == EngineState.Running;
        if (live) app.Engine.CopyFrame(frame);
        else themes.Single(t => t.Info.Id == app.Effect.Id).Composer.Colors.CopyTo(frame);
        LightWindow(delta, live);
        ShowStatus();
        ShowTimeLeft();
    }

    private void LightWindow(double delta, bool live)
    {
        if (source != (app.Effect.Id, live))
        {
            source = (app.Effect.Id, live);
            shown.CopyTo(before, 0);
            fade = 0;
        }
        fade = Math.Min(1, fade + delta / 0.5);
        power += ((live ? 1 : 0.12f) - power) * (1 - MathF.Exp((float)delta * -6)); // the lights go down in the room

        Vector3 sum = Vector3.Zero;
        float total = 0.000001f;
        for (int i = 0; i < shown.Length; i++)
        {
            var c = LightColors.Lift(frame[i]) * power;
            shown[i] = c = fade < 1 ? Vector3.Lerp(before[i], c, (float)fade) : c;
            float strongest = LightColors.Strongest(c), share = strongest / 255 * (strongest / 255) * (0.15f + (strongest - MathF.Min(c.X, MathF.Min(c.Y, c.Z))) / 255);
            sum += c * share;
            total += share;
        }
        var strongestLight = sum / total;
        // In the dark, between two flashes, the controls keep their colour.
        var target = live ? Vector3.Lerp(accent, LightColors.Vivid(strongestLight), MathF.Min(1, LightColors.Strongest(strongestLight) / 40)) : new Vector3(170, 170, 180);
        accent = Vector3.Lerp(accent, target, 1 - MathF.Exp((float)delta * -2.5f));
        LightColors.Set(Lit, accent);

        Board.SetColors(shown);
        Room.SetColors(shown);
        for (int i = 0; i < namePixels.Length; i++)
        {
            namePixels[i] = LightColors.ToPixel(LightColors.Readable(KeyField.At(shown, i % KeyField.Columns, i / KeyField.Columns), accent));
        }
        nameLight.WritePixels(new Int32Rect(0, 0, KeyField.Columns, KeyField.Rows), namePixels, KeyField.Columns * 4, 0);
        for (int i = 0; i < row.Length; i++) row[i] = LightColors.Readable(KeyField.At(shown, i, 2), accent);
        Speed.SetColors(row);
        Light.SetColors(row);
    }

    private void ShowStatus()
    {
        if (watch.Elapsed.TotalSeconds < problemUntil) return;
        SetStatus(app.Paused ? "En pause : Synapse a repris le clavier." : app.Engine.State switch
        {
            EngineState.Running => "Sur ton clavier en ce moment.",
            EngineState.KeyboardMissing => "Clavier introuvable. Vérifie son câble USB.",
            _ => "",
        });
    }

    private void SetStatus(string text)
    {
        if (Status.Text == text) return;
        Status.Text = text;
        // Screen readers only speak the new text when told about it.
        UIElementAutomationPeer.CreatePeerForElement(Status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void ShowCurrent()
    {
        loading = true;
        var settings = app.SettingsOf(app.Effect);
        EffectName.Text = app.Effect.Name;
        EffectText.Text = app.Effect.Text;
        Speed.Value = Math.Round(settings.Speed * 100);
        Light.Value = Math.Round(settings.Light * 100);
        if (app.Effect.UsesClock && Speed.IsKeyboardFocusWithin) Light.Focus(); // a disabled slider would lose the focus
        Speed.IsEnabled = !app.Effect.UsesClock; // the sun has its own pace
        SpeedLine.Opacity = Speed.IsEnabled ? 1 : 0.6;
        SpeedText.Text = app.Effect.UsesClock ? "réelle" : $"{Speed.Value:0} %";
        LightText.Text = $"{Light.Value:0} %";
        RippleBox.IsChecked = settings.Ripple;
        StartupBox.IsChecked = StartupEntry.Enabled;
        RotateBox.IsChecked = app.Rotates;
        if (shownRotation != app.RotationMinutes) RotationMinutes.Text = $"{shownRotation = app.RotationMinutes}";
        PauseButton.Content = app.Paused ? "Reprendre" : "Mettre en pause";
        bool timing = app.Countdown is not null;
        TimerMinutes.Visibility = TimerUnit.Visibility = timing ? Visibility.Collapsed : Visibility.Visible;
        TimerText.Visibility = timing ? Visibility.Visible : Visibility.Collapsed;
        TimerButton.Content = timing ? "Arrêter" : "Lancer";
        AutomationProperties.SetName(TimerButton, timing ? "Arrêter le minuteur" : "Lancer le minuteur");
        if (shownMinutes != app.TimerMinutes) TimerMinutes.Text = $"{shownMinutes = app.TimerMinutes}"; // keep what is being typed
        ShowTimeLeft();
        foreach (var theme in themes)
        {
            bool chosen = theme.Info.Id == app.Effect.Id;
            ThemeShelf.SetOpen(theme.Button, chosen, IsLoaded && SystemParameters.ClientAreaAnimation);
            theme.Button.IsChecked = chosen;
            theme.Composer.Settings = app.SettingsOf(theme.Info);
        }
        ShowStatus();
        loading = false;
    }

    private void OnSettingChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => ApplySettings();

    // Checked and Unchecked, not Click: a screen reader toggles a box without clicking it.
    private void OnSettingToggled(object sender, RoutedEventArgs e) => ApplySettings();

    private void ApplySettings()
    {
        if (loading || !IsInitialized) return;
        app.Change(new EffectSettings(Speed.Value / 100, Light.Value / 100, RippleBox.IsChecked == true));
    }

    private void OnPauseClick(object sender, RoutedEventArgs e) => app.SetPaused(!app.Paused);

    private void ShowTimeLeft()
    {
        if (app.Countdown is null) return;
        var left = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(app.Countdown.Remaining(Stopwatch.GetTimestamp()).TotalSeconds)));
        string text = left <= TimeSpan.Zero ? "Terminé" : left.TotalHours >= 1 ? $"{(int)left.TotalHours}:{left:mm\\:ss}" : $"{left.Minutes}:{left:ss}";
        if (TimerText.Text != text) TimerText.Text = text;
    }

    private void OnTimerClick(object sender, RoutedEventArgs e)
    {
        if (app.Countdown is not null) { app.SetTimer(null); return; }
        int longest = (int)Countdown.Longest.TotalMinutes;
        if (int.TryParse(TimerMinutes.Text, out int minutes) && minutes >= 1 && minutes <= longest)
        {
            problemUntil = 0;
            app.SetTimer(TimeSpan.FromMinutes(minutes));
            TimerButton.Focus(); // the box just disappeared
            return;
        }
        SetStatus($"Minuteur : entre un nombre de minutes, de 1 à {longest}.");
        problemUntil = watch.Elapsed.TotalSeconds + 8;
        TimerMinutes.Focus();
        TimerMinutes.SelectAll();
    }

    /// <summary>Enter starts the timer and moves to this button: a key held down must not press it again.</summary>
    private void OnTimerButtonKeyDown(object sender, KeyEventArgs e)
    {
        if (e.IsRepeat && e.Key == System.Windows.Input.Key.Enter) e.Handled = true;
    }

    private void OnTimerKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter) OnTimerClick(sender, e);
    }

    private void OnRotateToggled(object sender, RoutedEventArgs e)
    {
        if (!loading) app.SetRotation(RotateBox.IsChecked == true, app.RotationMinutes);
    }

    private void OnRotationKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter) KeepTypedRotation();
    }

    private void OnRotationLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is System.Windows.Controls.ContextMenu or MenuItem) return; // the right-click menu takes the focus for a moment
        KeepTypedRotation();
    }

    /// <summary>Once the number is complete, not at each digit: 15 would first be a 1.</summary>
    private void KeepTypedRotation()
    {
        if (int.TryParse(RotationMinutes.Text, out int minutes) && minutes is >= Rotation.ShortestMinutes and <= Rotation.LongestMinutes)
        {
            app.SetRotation(app.Rotates, minutes);
        }
        else
        {
            SetStatus($"Changement de thème : entre un nombre de minutes, de {Rotation.ShortestMinutes} à {Rotation.LongestMinutes}.");
            problemUntil = watch.Elapsed.TotalSeconds + 8;
        }
        RotationMinutes.Text = $"{app.RotationMinutes}";
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        try { StartupEntry.Enabled = StartupBox.IsChecked == true; }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            loading = true;
            StartupBox.IsChecked = StartupEntry.Enabled;
            loading = false;
            SetStatus("Windows a refusé de changer le démarrage automatique.");
            problemUntil = watch.Elapsed.TotalSeconds + 8;
        }
    }
}
