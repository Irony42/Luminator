using System.Text.Encodings.Web;
using System.Text.Json;
using Luminator.Core.Engine;

namespace Luminator.Core.Settings;

public sealed class LuminatorSettings
{
    public string Effect { get; set; } = "ocean";
    public bool Paused { get; set; }
    public bool KnowsTray { get; set; }
    public int TimerMinutes { get; set; } = 25;

    /// <summary>Goes from one classic to another by itself.</summary>
    public bool Rotate { get; set; }
    public int RotationMinutes { get; set; } = 15;
    public Dictionary<string, EffectSettings> Effects { get; set; } = [];

    public EffectSettings For(string effectId) => (Effects.GetValueOrDefault(effectId) ?? new EffectSettings()).Clamped();
}

/// <summary>One JSON file. A missing or damaged file gives the default settings.</summary>
public sealed class SettingsStore(string folder)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string FilePath { get; } = Path.Combine(folder, "settings.json");

    /// <summary>%APPDATA%\Luminator, or the folder in LUMINATOR_DATA for tests.</summary>
    public static SettingsStore Default() => new(Environment.GetEnvironmentVariable("LUMINATOR_DATA") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Luminator"));

    public LuminatorSettings Load()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                var settings = JsonSerializer.Deserialize<LuminatorSettings>(File.ReadAllText(FilePath), Options) ?? new LuminatorSettings();
                settings.Effects ??= []; // "Effects": null in the file
                return settings;
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or JsonException) { return new LuminatorSettings(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // An antivirus or a backup may hold the file for a moment when Windows starts.
                if (attempt == 5) return new LuminatorSettings();
                Thread.Sleep(100);
            }
        }
    }

    /// <summary>Writes a temporary file first, so a power cut never leaves half a file.</summary>
    public bool Save(LuminatorSettings settings)
    {
        try
        {
            Directory.CreateDirectory(folder);
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
            File.Move(temporary, FilePath, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
