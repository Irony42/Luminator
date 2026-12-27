using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Luminator.Core.Effects;
using Luminator.Core.Engine;
using Luminator.Core.Keyboard;
using Key = Luminator.Core.Keyboard.Key;

namespace Luminator.App;

/// <summary>Large live keyboard, settings of the current effect, and one animated thumbnail per effect.</summary>
public partial class MainWindow : Window
{
    private sealed record Thumbnail(EffectInfo Info, FrameComposer Composer, KeyboardView View, RadioButton Button);

    private readonly App app;
    private readonly List<Thumbnail> thumbnails = [];
    private readonly DispatcherTimer timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch watch = Stopwatch.StartNew();
    private readonly Vector3[] frame = new Vector3[KeyLayout.Keys.Count];
    private readonly float[] spectrum = new float[EffectCatalog.SpectrumSize];
    private readonly Key[] typed = [.. KeyLayout.Keys.Where(k => k.Row is > 1 and < 5 && k.X < 15 && k.Legend.Length == 1)];
    private double lastTick, nextKey, problemUntil;
    private bool loading, evenTick;
    private int shownMinutes, shownRotation;

    public MainWindow(App app)
    {
        this.app = app;
        InitializeComponent();
        foreach (var info in EffectCatalog.All) AddThumbnail(info);

        app.Changed += ShowCurrent;
        timer.Tick += (_, _) => Animate();
        IsVisibleChanged += (_, _) => UpdateTimer();
        StateChanged += (_, _) => UpdateTimer();
        Closing += (_, _) => KeepTypedRotation();
        Closed += (_, _) =>
        {
            timer.Stop();
            app.Changed -= ShowCurrent;
            app.OnWindowClosed();
        };

        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        ShowCurrent();
    }

    private void AddThumbnail(EffectInfo info)
    {
        var view = new KeyboardView { Look = KeyboardLook.Thumbnail };
        var button = new RadioButton { Style = (Style)Resources["Thumbnail"], Content = view, Tag = info.Name, GroupName = "effects", Margin = new Thickness(4, 0, 4, 18) };
        AutomationProperties.SetName(button, info.Name);
        button.Checked += (_, _) => { if (!loading) app.Choose(info); };
        button.Click += (_, _) => app.Choose(info); // also when already checked: ends the pause, starts its time again
        var composer = new FrameComposer(info, app.SettingsOf(info)) { FastDay = true };
        composer.Step(3, spectrum); // not the very first, dark frame
        thumbnails.Add(new Thumbnail(info, composer, view, button));
        (info.Reactive ? Reactives : Classics).Children.Add(button);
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
        foreach (var thumbnail in thumbnails)
        {
            if (key is not null && (thumbnail.Info.UsesKeys || thumbnail.Composer.Settings.Ripple)) thumbnail.Composer.Press(key);
            thumbnail.Composer.Step(delta, spectrum);
            if (evenTick) thumbnail.View.SetColors(thumbnail.Composer.Colors); // 15 pictures a second are enough
        }

        bool live = app.Engine.State == EngineState.Running;
        if (live) app.Engine.CopyFrame(frame);
        else thumbnails.Single(t => t.Info.Id == app.Effect.Id).Composer.Colors.CopyTo(frame);
        Glow.SetColors(frame, live ? 1 : 0.25);
        Caps.SetColors(frame, live ? 1 : 0.25);
        ShowStatus();
        ShowTimeLeft();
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
        foreach (var thumbnail in thumbnails)
        {
            thumbnail.Button.IsChecked = thumbnail.Info.Id == app.Effect.Id;
            thumbnail.Composer.Settings = app.SettingsOf(thumbnail.Info);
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
        // The clear button inside the box and the right-click menu take the focus for a moment.
        if (e.NewFocus is System.Windows.Controls.ContextMenu or MenuItem || e.NewFocus is Visual to && RotationMinutes.IsAncestorOf(to)) return;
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
