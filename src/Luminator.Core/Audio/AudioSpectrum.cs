using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace Luminator.Core.Audio;

public interface ISoundSource : IDisposable
{
    /// <summary>False once the output changed or disappeared: open a new source.</summary>
    bool IsAlive { get; }

    void Read(float[] levels);
}

/// <summary>Listens to what the PC plays (never to the microphone). Nothing is recorded.</summary>
/// <remarks>
/// Reads the sound from the engine thread, frame after frame. NAudio's own capture class works on a thread
/// where an error, such as the Windows sound service stopping, would end the whole program.
/// </remarks>
public sealed class AudioSpectrum : ISoundSource
{
    private const double SilenceMs = 150, CheckMs = 2000;
    private const long BufferDuration = 5_000_000; // half a second, in units of 100 ns

    private readonly MMDeviceEnumerator devices = new();
    private readonly MMDevice device;
    private readonly AudioClient client;
    private readonly AudioCaptureClient capture;
    private readonly SpectrumAnalyzer analyzer;
    private readonly int channels;
    private readonly string deviceId;
    private float[] samples = [];
    private long lastRead = Stopwatch.GetTimestamp(), lastSound, lastCheck = Stopwatch.GetTimestamp();

    private AudioSpectrum()
    {
        try
        {
            device = DefaultDevice();
            deviceId = device.ID;
            client = device.AudioClient;
            var format = client.MixFormat;
            if (format.BitsPerSample != 32) throw new NotSupportedException("The mixer always works in 32-bit float.");
            channels = format.Channels;
            analyzer = new SpectrumAnalyzer(format.SampleRate);
            client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.Loopback, BufferDuration, 0, format, Guid.Empty);
            capture = client.AudioCaptureClient;
            client.Start();
        }
        catch
        {
            client?.Dispose();
            device?.Dispose();
            devices.Dispose();
            throw;
        }
    }

    public bool IsAlive { get; private set; } = true;

    /// <summary>Returns null when the PC has no usable sound output for now.</summary>
    public static ISoundSource? TryOpen()
    {
        // .NET turns the error codes of sound drivers into many exception types: all of them mean "no sound".
        try { return new AudioSpectrum(); }
        catch (Exception) { return null; }
    }

    public void Read(float[] levels)
    {
        long now = Stopwatch.GetTimestamp();
        try
        {
            if (Drain()) lastSound = now;
            else if (Stopwatch.GetElapsedTime(lastSound, now).TotalMilliseconds > SilenceMs)
            {
                // Windows sends no data at all when nothing plays: feed silence so that the bars fall.
                for (int i = 0; i < SpectrumAnalyzer.Size; i++) analyzer.Add(0);
            }
            if (Stopwatch.GetElapsedTime(lastCheck, now).TotalMilliseconds > CheckMs)
            {
                lastCheck = now;
                using var current = DefaultDevice();
                if (current.ID != deviceId) IsAlive = false; // the sound now goes elsewhere
            }
        }
        catch (Exception) { IsAlive = false; } // output unplugged, or sound service stopped
        analyzer.Read(levels, Stopwatch.GetElapsedTime(lastRead, now).TotalSeconds);
        lastRead = now;
    }

    public void Dispose()
    {
        try { client.Dispose(); device.Dispose(); devices.Dispose(); }
        catch (Exception) { } // the output is already gone
    }

    private bool Drain()
    {
        bool any = false;
        while (capture.GetNextPacketSize() > 0)
        {
            nint data = capture.GetBuffer(out int frames, out var flags);
            int count = frames * channels;
            if (samples.Length < count) samples = new float[count];
            if ((flags & AudioClientBufferFlags.Silent) != 0) Array.Clear(samples, 0, count);
            else Marshal.Copy(data, samples, 0, count);
            capture.ReleaseBuffer(frames);

            for (int i = 0; i < count; i += channels)
            {
                float sum = 0;
                for (int c = 0; c < channels; c++) sum += samples[i + c];
                analyzer.Add(sum / channels);
            }
            any = true;
        }
        return any;
    }

    private MMDevice DefaultDevice() => devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
}
