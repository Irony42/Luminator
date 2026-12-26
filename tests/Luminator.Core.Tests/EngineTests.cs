using System.ComponentModel;
using System.Numerics;
using Luminator.Core.Audio;
using Luminator.Core.Effects;
using Luminator.Core.Engine;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Tests;

public class EngineTests
{
    private sealed class FakeKeyboard : IKeyboard
    {
        public volatile int Frames;
        public volatile bool Fails, Disposed;
        public void Show(byte[] rgb) { if (Fails) throw new Win32Exception(1167); Frames++; }
        public void Dispose() => Disposed = true;
    }

    private sealed class FakeHold : ISynapseHold
    {
        public volatile bool Held;
        public volatile int Taken;
        public void Take() { if (!Held) Taken++; Held = true; }
        public void Release() => Held = false;
    }

    private static void Eventually(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(8)));

    [Fact]
    public void Pausing_closes_the_keyboard_and_gives_it_back_to_Synapse()
    {
        var opened = new List<FakeKeyboard>();
        var hold = new FakeHold();
        using var engine = new LightingEngine(EffectCatalog.Get("ocean"), new(), openKeyboard: () => { opened.Add(new()); return opened[^1]; }, hold: hold);
        engine.Start();
        Eventually(() => engine.State == EngineState.Running && opened[0].Frames > 3);
        Assert.True(hold.Held);

        engine.SetPaused(true);
        Eventually(() => engine.State == EngineState.Paused);
        Assert.True(opened[0].Disposed);
        Assert.False(hold.Held);

        engine.SetPaused(false);
        Eventually(() => engine.State == EngineState.Running);
        Assert.Equal(2, opened.Count);
        Assert.True(hold.Held);
    }

    [Fact]
    public void Timer_reaches_the_keys_and_leaves_them_when_stopped()
    {
        var frame = new Vector3[KeyLayout.Keys.Count];
        int f1 = KeyLayout.Get("F1").Index;
        using var engine = new LightingEngine(EffectCatalog.Get("ocean"), new(), openKeyboard: () => new FakeKeyboard(), hold: new FakeHold());
        engine.Start();
        bool Green() { engine.CopyFrame(frame); return frame[f1] == new Vector3(0, 220, 80); }

        engine.SetCountdown(Countdown.Start(TimeSpan.FromMinutes(5)));
        Eventually(Green);
        engine.SetCountdown(null);
        Eventually(() => !Green());
    }

    [Fact]
    public void Keyboard_is_opened_again_after_a_failure()
    {
        var opened = new List<FakeKeyboard>();
        using var engine = new LightingEngine(EffectCatalog.Get("ocean"), new(), openKeyboard: () => { opened.Add(new()); return opened[^1]; }, hold: new FakeHold());
        engine.Start();
        Eventually(() => engine.State == EngineState.Running);
        opened[0].Fails = true;
        Eventually(() => opened.Count == 2 && engine.State == EngineState.Running);
        Assert.True(opened[0].Disposed);
    }

    [Fact]
    public void Synapse_is_not_held_without_a_keyboard()
    {
        var hold = new FakeHold();
        using var engine = new LightingEngine(EffectCatalog.Get("ocean"), new(), openKeyboard: () => null, hold: hold);
        engine.Start();
        Eventually(() => engine.State == EngineState.KeyboardMissing);
        Assert.False(hold.Held);
    }

    [Fact]
    public void Stopping_releases_everything_and_renewing_opens_a_new_session()
    {
        var keyboard = new FakeKeyboard();
        var hold = new FakeHold();
        var engine = new LightingEngine(EffectCatalog.Get("ocean"), new(), openKeyboard: () => keyboard, hold: hold);
        engine.Start();
        Eventually(() => hold.Taken == 1);
        engine.RenewHold();
        Eventually(() => hold.Taken == 2);
        engine.Dispose();
        Assert.True(keyboard.Disposed);
        Assert.False(hold.Held);
    }

    [Fact]
    public void Switching_effects_fades_from_the_last_frame()
    {
        var silence = new float[EffectCatalog.SpectrumSize];
        var composer = new FrameComposer(EffectCatalog.Get("ocean"), new());
        for (int i = 0; i < 60; i++) composer.Step(1 / 60.0, silence);
        var before = composer.Colors.ToArray();
        composer.Switch(EffectCatalog.Get("feu"), new());
        composer.Step(0.001, silence);
        double jump = before.Zip(composer.Colors.ToArray(), Vector3.Distance).Max();
        Assert.True(jump < 5, $"the first frame moved by {jump}");
    }

    [Fact]
    public void Every_cell_of_the_grid_follows_a_key_and_brightness_scales_it()
    {
        var rgb = new byte[OrnataUsb.FrameLength];
        var colors = KeyLayout.Keys.Select(k => new Vector3(k.Index + 1, 300, -5)).ToArray();
        KeyGrid.Pack(colors, rgb);
        foreach (var key in KeyLayout.Keys)
            Assert.Equal((key.Index + 1, 255, 0), (rgb[key.Cell * 3], rgb[key.Cell * 3 + 1], rgb[key.Cell * 3 + 2]));
        Assert.All(Enumerable.Range(0, 132), cell => Assert.NotEqual(0, rgb[cell * 3]));

        var silence = new float[EffectCatalog.SpectrumSize];
        var full = new FrameComposer(EffectCatalog.Get("ocean"), new());
        var half = new FrameComposer(EffectCatalog.Get("ocean"), new(Light: 0.5));
        full.Step(1, silence); half.Step(1, silence);
        Assert.Equal(full.Colors[40].Z / 2, half.Colors[40].Z, 3);
    }

    [Theory]
    [InlineData(80, 0, 6)]
    [InlineData(9000, 17, 22)]
    public void Spectrum_puts_bass_left_and_treble_right(double frequency, int first, int last)
    {
        var levels = new float[EffectCatalog.SpectrumSize];
        foreach (double volume in new[] { 0.5, 0.02 })
        {
            var analyzer = new SpectrumAnalyzer(48_000);
            for (int i = 0; i < 4096; i++) analyzer.Add((float)(volume * Math.Sin(2 * Math.PI * frequency * i / 48_000)));
            analyzer.Read(levels, 1 / 60.0);
            Assert.InRange(Array.IndexOf(levels, levels.Max()), first, last);
            Assert.True(levels.Max() > 0.95, $"max {levels.Max()} at volume {volume}");
        }
    }

    private sealed class FakeSound(bool alive) : ISoundSource
    {
        public volatile int Reads;
        public volatile bool Fails, Disposed;
        public bool IsAlive => alive;
        public void Read(float[] levels) { if (Fails) throw new InvalidOperationException(); Reads++; levels.AsSpan().Fill(1); }
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public void Sound_is_opened_for_the_equalizer_only_and_survives_errors()
    {
        var opened = new List<FakeSound>();
        var keyboard = new FakeKeyboard();
        using var engine = new LightingEngine(EffectCatalog.Get("ocean"), new(), openKeyboard: () => keyboard, hold: new FakeHold(),
            openSound: () => { opened.Add(new(alive: true)); return opened[^1]; });
        engine.Start();
        Eventually(() => keyboard.Frames > 5);
        Assert.Empty(opened);

        engine.Apply(EffectCatalog.Get("egaliseur"), new());
        Eventually(() => opened.Count == 1 && opened[0].Reads > 3);
        opened[0].Fails = true;
        Eventually(() => opened.Count == 2 && opened[1].Reads > 3);
        Assert.True(opened[0].Disposed);

        engine.Apply(EffectCatalog.Get("ocean"), new());
        Eventually(() => opened[1].Disposed);
    }

    [Fact]
    public void Missing_or_dead_sound_does_not_stop_the_frames()
    {
        foreach (Func<ISoundSource?> open in new Func<ISoundSource?>[] { () => null, () => new FakeSound(alive: false), () => throw new UnauthorizedAccessException() })
        {
            var keyboard = new FakeKeyboard();
            using var engine = new LightingEngine(EffectCatalog.Get("egaliseur"), new(), openKeyboard: () => keyboard, hold: new FakeHold(), openSound: open);
            engine.Start();
            Eventually(() => keyboard.Frames > 5);
        }
    }

    [Fact]
    public void One_bad_sample_does_not_spoil_the_spectrum()
    {
        var levels = new float[EffectCatalog.SpectrumSize];
        var analyzer = new SpectrumAnalyzer(48_000);
        analyzer.Add(float.NaN);
        analyzer.Add(float.PositiveInfinity);
        analyzer.Read(levels, 1 / 60.0);
        Assert.All(levels, v => Assert.True(float.IsFinite(v)));
    }

    [Fact]
    public void Silence_leaves_the_bars_down()
    {
        var levels = new float[EffectCatalog.SpectrumSize];
        new SpectrumAnalyzer(48_000).Read(levels, 1 / 60.0);
        Assert.All(levels, v => Assert.Equal(0, v));
    }

    [Fact]
    public void Scan_codes_are_unique_and_only_two_keys_have_none()
    {
        Assert.Equal(["Pause", "Fn"], KeyLayout.Keys.Where(k => k.ScanCode == 0).Select(k => k.Code));
        Assert.Equal("KeyQ", KeyLayout.FromScanCode(0x10)?.Code);
        Assert.Equal("ArrowUp", KeyLayout.FromScanCode(0xE048)?.Code);
        Assert.Null(KeyLayout.FromScanCode(0xE02A));
    }
}
