using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Numerics;
using Luminator.Core.Audio;
using Luminator.Core.Effects;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Engine;

public enum EngineState { Starting, Running, KeyboardMissing, Paused }

/// <summary>Draws the current effect and sends it to the keyboard, on its own thread.</summary>
/// <remarks>
/// The thread runs above the normal priority: with the processor at 100 %, a normal thread took up to
/// 440 ms to send a frame. It is idle most of the time: it waits for the keyboard.
/// </remarks>
public sealed class LightingEngine : IDisposable
{
    public const int FramesPerSecond = 60;
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(2);

    private readonly Func<IKeyboard?> openKeyboard;
    private readonly ISynapseHold hold;
    private readonly Func<ISoundSource?> openSound;
    private readonly Thread thread;
    private readonly AutoResetEvent wakeUp = new(false);
    private readonly ConcurrentQueue<Key> pressed = new();
    private readonly Lock gate = new();
    private readonly Vector3[] lastFrame = new Vector3[KeyLayout.Keys.Count];

    private EffectInfo info;
    private EffectSettings settings;
    private Countdown? countdown;
    private bool paused, renewHold;
    private volatile bool stopping;
    private volatile EngineState state = EngineState.Starting;

    public LightingEngine(EffectInfo info, EffectSettings settings, bool paused = false,
        Func<IKeyboard?>? openKeyboard = null, ISynapseHold? hold = null, Func<ISoundSource?>? openSound = null)
    {
        this.info = info;
        this.settings = settings;
        this.paused = paused;
        this.openKeyboard = openKeyboard ?? OrnataUsb.TryOpen;
        this.hold = hold ?? new SynapseHold();
        this.openSound = openSound ?? AudioSpectrum.TryOpen;
        thread = new Thread(Run) { Name = "Lighting", IsBackground = true, Priority = ThreadPriority.Highest };
    }

    public EngineState State => state;

    /// <summary>Raised on the engine thread after each frame, with the milliseconds since the previous one.</summary>
    public event Action<double>? FrameShown;

    public void Start() => thread.Start();

    public void Apply(EffectInfo effect, EffectSettings effectSettings)
    {
        lock (gate) { info = effect; settings = effectSettings; }
    }

    /// <summary>Shows a timer over the effect, or none.</summary>
    public void SetCountdown(Countdown? value)
    {
        lock (gate) countdown = value;
    }

    public void SetPaused(bool value)
    {
        lock (gate) paused = value;
        wakeUp.Set();
    }

    /// <summary>Opens a new session with Synapse, after the PC slept or the user came back.</summary>
    public void RenewHold()
    {
        lock (gate) renewHold = true;
        wakeUp.Set();
    }

    public void Press(Key key)
    {
        if (state == EngineState.Running) pressed.Enqueue(key);
    }

    /// <summary>Copies the colours now on the keys.</summary>
    public void CopyFrame(Span<Vector3> destination)
    {
        lock (gate) lastFrame.CopyTo(destination);
    }

    public void Dispose()
    {
        stopping = true;
        wakeUp.Set();
        if (thread.IsAlive) thread.Join(TimeSpan.FromSeconds(3));
    }

    private void Run()
    {
        while (!stopping)
        {
            // Nothing that goes wrong with a frame may end the program: start again in a moment.
            try { Play(); }
            catch (Exception)
            {
                state = EngineState.KeyboardMissing;
                wakeUp.WaitOne(Retry);
            }
        }
    }

    private void Play()
    {
        IKeyboard? keyboard = null;
        ISoundSource? sound = null;
        long soundRetryAt = 0;
        var composer = new FrameComposer(info, settings);
        var spectrum = new float[EffectCatalog.SpectrumSize];
        var rgb = new byte[OrnataUsb.FrameLength];
        using var clock = new FrameClock(FramesPerSecond, wakeUp);
        long last = Stopwatch.GetTimestamp();

        try
        {
            while (!stopping)
            {
                bool isPaused, renew;
                lock (gate)
                {
                    isPaused = paused;
                    renew = renewHold;
                    renewHold = false;
                    composer.Switch(info, settings);
                    composer.Countdown = countdown;
                }

                if (isPaused)
                {
                    Close(ref keyboard);
                    CloseSound(ref sound);
                    hold.Release();
                    state = EngineState.Paused;
                    wakeUp.WaitOne();
                    continue;
                }

                if (renew) hold.Release();
                if (keyboard is null && (keyboard = openKeyboard()) is null)
                {
                    hold.Release();
                    state = EngineState.KeyboardMissing;
                    wakeUp.WaitOne(Retry);
                    continue;
                }
                hold.Take();

                if (!composer.Info.UsesSound || sound is { IsAlive: false }) CloseSound(ref sound);
                if (composer.Info.UsesSound && sound is null && Stopwatch.GetTimestamp() >= soundRetryAt)
                {
                    try { sound = openSound(); }
                    catch (Exception) { sound = null; } // the light goes on without sound
                    soundRetryAt = Stopwatch.GetTimestamp() + (long)(Retry.TotalSeconds * Stopwatch.Frequency);
                }
                if (sound is null) Array.Clear(spectrum); else sound.Read(spectrum);

                while (pressed.TryDequeue(out var key)) composer.Press(key);
                long now = Stopwatch.GetTimestamp();
                double elapsed = Stopwatch.GetElapsedTime(last, now).TotalSeconds;
                last = now;
                composer.Step(Math.Min(0.1, elapsed), spectrum);
                KeyGrid.Pack(composer.Colors, rgb);
                try { keyboard.Show(rgb); }
                catch (Win32Exception)
                {
                    // Unplugged, or the PC is going to sleep: open it again in a moment.
                    Close(ref keyboard);
                    state = EngineState.KeyboardMissing;
                    wakeUp.WaitOne(Retry);
                    continue;
                }
                lock (gate) composer.Colors.CopyTo(lastFrame);
                state = EngineState.Running;
                FrameShown?.Invoke(elapsed * 1000);
                clock.Wait();
            }
        }
        finally
        {
            Close(ref keyboard);
            CloseSound(ref sound);
            hold.Release();
        }
    }

    private static void Close(ref IKeyboard? keyboard) { keyboard?.Dispose(); keyboard = null; }

    private static void CloseSound(ref ISoundSource? sound) { sound?.Dispose(); sound = null; }
}
