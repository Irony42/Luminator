namespace Luminator.Core.Effects;

/// <summary>Picks the next classic at random. Each one comes once before any of them comes back.</summary>
public sealed class Rotation(Random random)
{
    public const int ShortestMinutes = 1, LongestMinutes = 600;

    private readonly List<EffectInfo> left = [];

    public EffectInfo Next(EffectInfo current)
    {
        left.Remove(current);
        if (left.Count == 0) left.AddRange(EffectCatalog.All.Where(e => !e.Reactive && e != current));
        var next = left[random.Next(left.Count)];
        left.Remove(next);
        return next;
    }
}
