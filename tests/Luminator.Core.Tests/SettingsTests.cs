using Luminator.Core.Engine;
using Luminator.Core.Settings;

namespace Luminator.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "luminator-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    [Fact]
    public void Settings_survive_a_restart()
    {
        var store = new SettingsStore(folder);
        var settings = new LuminatorSettings { Effect = "feu", Paused = true, Rotate = true, RotationMinutes = 40 };
        settings.Effects["feu"] = new EffectSettings(0.5, 0.8, true);
        Assert.True(store.Save(settings));
        var loaded = store.Load();
        Assert.Equal(("feu", true), (loaded.Effect, loaded.Paused));
        Assert.Equal((true, 40), (loaded.Rotate, loaded.RotationMinutes));
        Assert.Equal(new EffectSettings(0.5, 0.8, true), loaded.For("feu"));
        Assert.Equal(new EffectSettings(), loaded.For("ocean"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{ "TimerMinutes": 25 }""")]
    [InlineData("""{ "Effects": null }""")]
    [InlineData("""{ "Effects": { "ocean": null } }""")]
    public void Damaged_file_gives_the_defaults(string content)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"), content);
        var loaded = new SettingsStore(folder).Load();
        Assert.Equal("ocean", loaded.Effect);
        Assert.Equal((false, 15), (loaded.Rotate, loaded.RotationMinutes));
        Assert.Equal(new EffectSettings(), loaded.For("ocean"));
    }

    [Fact]
    public void Values_out_of_range_are_brought_back()
    {
        var settings = new LuminatorSettings();
        settings.Effects["ocean"] = new EffectSettings(50, 0);
        Assert.Equal(new EffectSettings(2, 0.2), settings.For("ocean"));
    }
}
