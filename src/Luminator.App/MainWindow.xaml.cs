using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Luminator.Core.Effects;
using Luminator.Core.Engine;
using Luminator.Core.Keyboard;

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
    private double lastTick, nextKey;
    private bool loading, evenTick;

    public MainWindow(App app)
    {
        this.app = app;
        InitializeComponent();
        foreach (var info in EffectCatalog.All) AddThumbnail(info);

        app.Changed += ShowCurrent;
        timer.Tick += (_, _) => Animate();
        IsVisibleChanged += (_, _) => UpdateTimer();
        StateChanged += (_, _) => UpdateTimer();
        Closed += (_, _) =>
        {
            timer.Stop();
            app.Changed -= ShowCurrent;
            app.OnWindowClosed();
        };

        // The taller part of the thumbnails must stay reachable on a small screen.
        MaxHeight = SystemParameters.WorkArea.Height;
        Height = Math.Min(Height, MaxHeight);
        ShowCurrent();
    }

    private void AddThumbnail(EffectInfo info)
    {
        var view = new KeyboardView { Look = KeyboardLook.Thumbnail };
        var button = new RadioButton { Style = (Style)Resources["Thumbnail"], Content = view, Tag = info.Name, GroupName = "effects", Margin = new Thickness(4, 0, 4, 18) };
        System.Windows.Automation.AutomationProperties.SetName(button, info.Name);
        button.Checked += (_, _) => { if (!loading) app.Choose(info); };
        button.Click += (_, _) => { if (app.Paused) app.Choose(info); }; // the current effect, already checked
        var composer = new FrameComposer(info, app.SettingsOf(info));
        composer.Step(3, spectrum); // not the very first, dark frame
        thumbnails.Add(new Thumbnail(info, composer, view, button));
        Thumbnails.Children.Add(button);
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
    }

    private void ShowStatus()
    {
        string text = app.Paused ? "En pause : Synapse a repris le clavier." : app.Engine.State switch
        {
            EngineState.Running => "Sur ton clavier en ce moment.",
            EngineState.KeyboardMissing => "Clavier introuvable. Vérifie son câble USB.",
            _ => "",
        };
        if (Status.Text != text) Status.Text = text;
    }

    private void ShowCurrent()
    {
        loading = true;
        var settings = app.SettingsOf(app.Effect);
        EffectName.Text = app.Effect.Name;
        EffectText.Text = app.Effect.Text;
        Speed.Value = Math.Round(settings.Speed * 100);
        Light.Value = Math.Round(settings.Light * 100);
        SpeedText.Text = $"{Speed.Value:0} %";
        LightText.Text = $"{Light.Value:0} %";
        RippleBox.IsChecked = settings.Ripple;
        StartupBox.IsChecked = StartupEntry.Enabled;
        PauseButton.Content = app.Paused ? "Reprendre" : "Mettre en pause";
        foreach (var thumbnail in thumbnails)
        {
            thumbnail.Button.IsChecked = thumbnail.Info.Id == app.Effect.Id;
            thumbnail.Composer.Settings = app.SettingsOf(thumbnail.Info);
        }
        ShowStatus();
        loading = false;
    }

    private void OnSettingChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => ApplySettings();

    private void OnSettingClick(object sender, RoutedEventArgs e) => ApplySettings();

    private void ApplySettings()
    {
        if (loading || !IsInitialized) return;
        app.Change(new EffectSettings(Speed.Value / 100, Light.Value / 100, RippleBox.IsChecked == true));
    }

    private void OnPauseClick(object sender, RoutedEventArgs e) => app.SetPaused(!app.Paused);

    private void OnStartupClick(object sender, RoutedEventArgs e)
    {
        try { StartupEntry.Enabled = StartupBox.IsChecked == true; }
        catch (Exception error) when (error is UnauthorizedAccessException or System.IO.IOException)
        {
            StartupBox.IsChecked = StartupEntry.Enabled;
            Status.Text = "Windows a refusé de changer le démarrage automatique.";
        }
    }
}
