using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Luminator.Core.Effects;
using Luminator.Core.Engine;
using Luminator.Core.Settings;
using Microsoft.Win32;

namespace Luminator.App;

public partial class App : Application
{
    /// <summary>Starts with the icon only, without the window.</summary>
    public const string HiddenOption = "--hidden";

    private const string InstanceName = "Luminator-5f1c1a6e";

    private Mutex? instance;
    private EventWaitHandle? showRequest;
    private SettingsStore store = null!;
    private LuminatorSettings settings = null!;
    private LightingEngine engine = null!;
    private KeyPressListener listener = null!;
    private TrayIcon tray = null!;
    private MainWindow? window;
    private DispatcherTimer saveTimer = null!, countdownTimer = null!;
    private bool timerOver;
    private bool quitting;

    public EffectInfo Effect { get; private set; } = null!;
    public bool Paused => settings.Paused;
    public LightingEngine Engine => engine;
    public int TimerMinutes => Math.Clamp(settings.TimerMinutes, 1, (int)Countdown.Longest.TotalMinutes);

    /// <summary>The running timer. Stays a few seconds after its end, while the keyboard flashes.</summary>
    public Countdown? Countdown { get; private set; }

    /// <summary>The effect, its settings or the pause changed.</summary>
    public event Action? Changed;

    public EffectSettings SettingsOf(EffectInfo info) => settings.For(info.Id);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(true, InstanceName, out bool first);
        showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + "-show");
        if (!first)
        {
            showRequest.Set(); // the running copy opens its window
            Shutdown();
            return;
        }

        StayRegularInBackground();
        store = SettingsStore.Default();
        settings = store.Load();
        Effect = EffectCatalog.Get(settings.Effect);
        engine = new LightingEngine(Effect, settings.For(Effect.Id), settings.Paused);
        listener = new KeyPressListener(engine.Press);
        tray = new TrayIcon(Choose, () => SetPaused(!Paused), SetTimer, OpenWindow, Quit);
        countdownTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(500) };
        countdownTimer.Tick += (_, _) => FollowTimer();
        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        saveTimer.Tick += (_, _) => Save();

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        ThreadPool.RegisterWaitForSingleObject(showRequest, (_, _) => Dispatcher.BeginInvoke(OpenWindow), null, Timeout.Infinite, false);
        StartupEntry.Refresh();

        Refresh();
        saveTimer.Stop(); // nothing changed yet
        engine.Start();
        if (!e.Args.Contains(HiddenOption)) OpenWindow();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        quitting = true;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (engine is not null)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            Save();
            listener.Dispose();
            engine.Dispose(); // gives the keyboard back to Synapse
            tray.Dispose();
        }
        instance?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Shows an effect on the keyboard. Choosing one also ends the pause.</summary>
    public void Choose(EffectInfo info)
    {
        Effect = info;
        settings.Effect = info.Id;
        settings.Paused = false;
        Refresh();
    }

    public void SetPaused(bool paused)
    {
        settings.Paused = paused;
        Refresh();
    }

    public void Change(EffectSettings changed)
    {
        settings.Effects[Effect.Id] = changed;
        Refresh();
    }

    /// <summary>Starts a timer in place of the current one, or stops it.</summary>
    public void SetTimer(TimeSpan? duration)
    {
        if (duration is { } chosen) settings.TimerMinutes = (int)chosen.TotalMinutes;
        ShowTimer(duration is { } time ? Countdown.Start(time) : null);
        Refresh();
    }

    private void ShowTimer(Countdown? countdown)
    {
        Countdown = countdown;
        timerOver = false;
        engine.SetCountdown(countdown);
        countdownTimer.IsEnabled = countdown is not null;
        tray.UpdateTimer(countdown?.Duration, canStop: countdown is not null);
    }

    private void FollowTimer()
    {
        if (Countdown is null) return;
        long now = Stopwatch.GetTimestamp();
        var left = Countdown.Remaining(now);
        if (left > TimeSpan.Zero) { tray.UpdateTimer(left, canStop: true); return; }
        if (!timerOver)
        {
            timerOver = true;
            if (left < TimeSpan.FromSeconds(-2))
            {
                Countdown = Countdown.EndingAt(now);
                engine.SetCountdown(Countdown);
            }
            tray.UpdateTimer(null, canStop: true);
            tray.SayTimerOver(Countdown.Duration);
            Changed?.Invoke();
            return;
        }
        if (-left.TotalSeconds > CountdownLight.AlarmSeconds)
        {
            ShowTimer(null);
            Changed?.Invoke();
        }
    }

    public void OnWindowClosed()
    {
        window = null;
        if (quitting || settings.KnowsTray) return;
        settings.KnowsTray = true;
        Save();
        tray.SayStillRunning();
    }

    private void Quit()
    {
        quitting = true;
        Shutdown();
    }

    private void Refresh()
    {
        var current = settings.For(Effect.Id);
        engine.Apply(Effect, current);
        engine.SetPaused(settings.Paused);
        listener.Listening = !settings.Paused && (Effect.UsesKeys || current.Ripple);
        tray.Update(Effect, settings.Paused);
        saveTimer.Stop();
        saveTimer.Start();
        Changed?.Invoke();
    }

    private void Save()
    {
        saveTimer.Stop();
        store.Save(settings);
    }

    private void OpenWindow()
    {
        window ??= new MainWindow(this);
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) engine.RenewHold();
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock) engine.RenewHold();
    }

    /// <summary>Asks Windows 11 not to slow down a program that has no visible window.</summary>
    private static void StayRegularInBackground()
    {
        const int powerThrottling = 4;
        var state = new PowerThrottling { Version = 1, ControlMask = 1 | 4, StateMask = 0 }; // execution speed, timer resolution
        _ = SetProcessInformation(-1, powerThrottling, ref state, Marshal.SizeOf<PowerThrottling>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottling { public uint Version, ControlMask, StateMask; }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(nint process, int kind, ref PowerThrottling information, int size);
}
