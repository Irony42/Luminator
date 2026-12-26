using NAudio.Dsp;

namespace Luminator.Core.Audio;

/// <summary>Turns sound samples into one level per column of keys, bass first, 0 to 1.</summary>
/// <remarks>The scale follows the loudest recent band, so the bars look the same at any volume.</remarks>
public sealed class SpectrumAnalyzer(int sampleRate)
{
    private const int Power = 11;
    public const int Size = 1 << Power; // 43 ms at 48 kHz
    private const double Lowest = 45, Highest = 14_000;
    private const double RangeDb = 36, QuietDb = -62, FallDbPerSecond = 4;

    private readonly float[] ring = new float[Size];
    private readonly Complex[] bins = new Complex[Size];
    private int position;
    private double loudest = QuietDb;

    public void Add(float sample)
    {
        ring[position] = float.IsFinite(sample) ? sample : 0; // one bad value would spoil every later frame
        position = (position + 1) % Size;
    }

    public void Read(float[] levels, double elapsedSeconds)
    {
        for (int i = 0; i < Size; i++)
        {
            bins[i].X = (float)(ring[(position + i) % Size] * FastFourierTransform.HannWindow(i, Size));
            bins[i].Y = 0;
        }
        FastFourierTransform.FFT(true, Power, bins);

        double step = Math.Pow(Highest / Lowest, 1.0 / levels.Length), from = Lowest, peak = QuietDb;
        Span<double> db = stackalloc double[levels.Length];
        for (int band = 0; band < levels.Length; band++, from *= step)
        {
            // High notes carry less energy than bass: lift them by 3 dB per octave.
            db[band] = 20 * Math.Log10(Magnitude(from, from * step) + 1e-9) + 3 * Math.Log2(from / Lowest);
            peak = Math.Max(peak, db[band]);
        }
        loudest = Math.Max(peak, loudest - FallDbPerSecond * elapsedSeconds);
        for (int band = 0; band < levels.Length; band++)
            levels[band] = (float)Math.Clamp((db[band] - (loudest - RangeDb)) / RangeDb, 0, 1);
        if (loudest <= QuietDb) Array.Clear(levels);
    }

    private double Magnitude(double low, double high)
    {
        double width = (double)sampleRate / Size, max = 0;
        int first = Math.Max(1, (int)Math.Round(low / width)), last = Math.Min(Size / 2 - 1, Math.Max(first, (int)(high / width)));
        for (int i = first; i <= last; i++) max = Math.Max(max, Math.Sqrt(bins[i].X * bins[i].X + bins[i].Y * bins[i].Y));
        return max;
    }
}
