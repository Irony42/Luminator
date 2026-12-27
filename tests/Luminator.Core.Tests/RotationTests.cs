using Luminator.Core.Effects;

namespace Luminator.Core.Tests;

public class RotationTests
{
    private static readonly EffectInfo[] Classics = [.. EffectCatalog.All.Where(e => !e.Reactive)];

    [Fact]
    public void Heat_and_sound_are_the_only_reactive_effects() =>
        Assert.Equal(["chaleur", "egaliseur"], EffectCatalog.All.Where(e => e.Reactive).Select(e => e.Id));

    [Fact]
    public void Every_classic_comes_once_before_any_comes_back()
    {
        var rotation = new Rotation(new Random(1));
        var current = EffectCatalog.Get("ocean");
        for (int round = 0; round < 50; round++)
        {
            var seen = new List<EffectInfo>();
            for (int i = 0; i < Classics.Length - 1; i++)
            {
                var next = rotation.Next(current);
                Assert.NotEqual(current, next);
                Assert.False(next.Reactive);
                seen.Add(current = next);
            }
            Assert.Equal(seen.Count, seen.Distinct().Count());
        }
    }

    [Fact]
    public void An_effect_chosen_by_hand_does_not_come_back_at_once()
    {
        var rotation = new Rotation(new Random(2));
        var current = EffectCatalog.Get("ocean");
        for (int i = 0; i < 500; i++)
        {
            current = Classics[i % Classics.Length];
            Assert.NotEqual(current, rotation.Next(current));
        }
    }
}
