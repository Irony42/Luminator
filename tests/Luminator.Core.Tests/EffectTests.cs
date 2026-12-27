using System.Numerics;
using System.Text.Json;
using Luminator.Core.Effects;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Tests;

/// <summary>The C# effects must draw what the preview page draws (Golden/make-golden.mjs).</summary>
public class EffectTests
{
    private static readonly JsonElement Golden =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Golden", "golden.json"))).RootElement;

    public static TheoryData<string> Ids => [.. EffectCatalog.All.Select(e => e.Id)];

    [Fact]
    public void Layout_matches_the_preview_page()
    {
        var expected = Golden.GetProperty("keys").EnumerateArray().ToList();
        Assert.Equal(expected.Count, KeyLayout.Keys.Count);
        foreach (var (key, e) in KeyLayout.Keys.Zip(expected))
        {
            Assert.Equal((e[0].GetString(), e[1].GetString(), e[2].GetInt32(), e[3].GetInt32()), (key.Code, key.Legend, key.Row, key.Column));
            Assert.Equal((e[4].GetDouble(), e[5].GetDouble(), e[6].GetDouble()), (key.X, key.Y, key.Width));
        }
    }

    [Theory, MemberData(nameof(Ids))]
    public void Effect_draws_the_same_colours_as_the_preview_page(string id)
    {
        var typed = Golden.GetProperty("typed").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetString()!);
        var kept = Golden.GetProperty("effects").GetProperty(id);
        var effect = EffectCatalog.All.Single(e => e.Id == id).Create();
        var colors = new Vector3[KeyLayout.Keys.Count];
        var spectrum = new float[EffectCatalog.SpectrumSize];
        var presses = new List<KeyPress>();
        double t = 0, delta = 1.0 / Golden.GetProperty("fps").GetInt32();
        double hours = Golden.GetProperty("hours").GetDouble();
        int compared = 0, last = kept.EnumerateObject().Max(p => int.Parse(p.Name));

        for (int i = 0; i <= last; i++)
        {
            foreach (var p in presses) p.Age += delta;
            presses.RemoveAll(p => p.Age > 2);
            if (typed.TryGetValue(i, out string? code)) presses.Add(new KeyPress(i, KeyLayout.Get(code)));
            t += delta;
            Equalizer.Simulate(t, spectrum);
            effect.Render(new FrameInput(t, delta, presses, spectrum, (4 + t * hours) % 24), colors);
            if (!kept.TryGetProperty(i.ToString(), out var frame)) continue;
            compared++;
            var expected = frame.EnumerateArray().Select(v => v.GetSingle()).ToArray();
            for (int k = 0; k < colors.Length; k++)
                for (int channel = 0; channel < 3; channel++)
                    Assert.True(Math.Abs(expected[k * 3 + channel] - colors[k][channel]) < 0.1,
                        $"{id}, frame {i}, key {KeyLayout.Keys[k].Code}, channel {channel}: expected {expected[k * 3 + channel]}, got {colors[k][channel]}");
        }
        Assert.True(compared >= 8);
    }
}
