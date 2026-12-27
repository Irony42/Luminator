using System.Numerics;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Effects;

/// <summary>A key press seen by the effects. <see cref="Id"/> grows by one at each press.</summary>
public sealed class KeyPress(long id, Key key)
{
    public long Id { get; } = id;
    public Key Key { get; } = key;
    public double Age { get; set; }
}

/// <summary>What an effect gets for one frame. Times are in seconds.</summary>
/// <param name="Spectrum">Sound level per column of keys, bass first, 0 to 1.</param>
public readonly record struct FrameInput(double Time, double Delta, IReadOnlyList<KeyPress> Presses, float[] Spectrum);

public interface IEffect
{
    /// <summary>Writes one colour per key, in the order of <see cref="KeyLayout.Keys"/>.</summary>
    void Render(in FrameInput frame, Span<Vector3> colors);
}

public sealed record EffectInfo(string Id, string Name, string Text, Func<IEffect> Create, bool UsesKeys = false, bool UsesSound = false);

public static class EffectCatalog
{
    public const int SpectrumSize = 23;

    public static IReadOnlyList<EffectInfo> All { get; } =
    [
        new("feu", "Feu de camp", "Des flammes montent de la barre d’espace et s’éteignent vers les touches F.", () => new Fire()),
        new("aurore", "Aurore boréale", "Des voiles verts et violets glissent lentement sur un fond de nuit.", () => new Aurora()),
        new("pluie", "Pluie d’orage", "Des gouttes tombent de haut en bas. De temps en temps, un éclair doux.", () => new Rain()),
        new("ocean", "Océan", "La houle traverse le clavier, avec un peu d’écume sur les crêtes.", () => new Ocean()),
        new("nuit", "Nuit étoilée", "Les touches scintillent une à une, et une étoile filante passe parfois.", () => new Night()),
        new("lave", "Lampe à lave", "De grosses bulles rouges et orange montent, se rejoignent et se séparent.", () => new Lava()),
        new("projections", "Projections", "Des couleurs au hasard partent du centre et allument les touches une à une, des bords vers le milieu.", () => new Projections()),
        new("chaleur", "Traces de chaleur", "Les touches que tu utilises chauffent du bleu au rouge, puis refroidissent.", () => new HeatMap(), UsesKeys: true),
        new("egaliseur", "Égaliseur", "Les graves à gauche, les aigus à droite, au rythme du son du PC.", () => new Equalizer(), UsesSound: true),
    ];

    public static EffectInfo Get(string? id) => All.FirstOrDefault(e => e.Id == id) ?? All.First(e => e.Id == "ocean");
}
