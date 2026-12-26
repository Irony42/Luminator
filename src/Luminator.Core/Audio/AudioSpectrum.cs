using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Luminator.Core.Audio;

public interface ISoundSource : IDisposable
{
    /// <summary>False once the output changed or disappeared: open a new source.</summary>
    bool IsAlive { get; }

    void Read(float[] levels);
}

/// <summary>Listens to what the PC plays (never to the microphone). Nothing is recorded.</summary>
public sealed class AudioSpectrum : ISoundSource
{
    private readonly WasapiLoopbackCapture capture;
    private readonly SpectrumAnalyzer analyzer;
    private readonly string deviceId;
    private readonly Lock gate = new();
    private long lastRead = Stopwatch.GetTimestamp(), lastSound, lastCheck = Stopwatch.GetTimestamp();
    private volatile bool alive = true;

    private AudioSpectrum(MMDevice device)
    {
        deviceId = device.ID;
        capture = new WasapiLoopbackCapture(device);
        analyzer = new SpectrumAnalyzer(capture.WaveFormat.SampleRate);
        capture.DataAvailable += OnData;
        capture.RecordingStopped += (_, _) => alive = false;
    }

    public bool IsAlive => alive;

    public static ISoundSource? TryOpen()
    {
        try
        {
            using var devices = new MMDeviceEnumerator();
            var source = new AudioSpectrum(devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia));
            source.capture.StartRecording();
            return source;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or NotSupportedException) { return null; } // no sound output
    }

    public void Read(float[] levels)
    {
        long now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(lastCheck, now).TotalSeconds > 2)
        {
            lastCheck = now;
            if (DefaultDevice() != deviceId) alive = false;
        }
        lock (gate)
        {
            // Windows sends no data at all when nothing plays: feed silence so that the bars fall.
            if (Stopwatch.GetElapsedTime(lastSound, now).TotalMilliseconds > 100)
                for (int i = 0; i < 4096; i++) analyzer.Add(0);
            analyzer.Read(levels, Stopwatch.GetElapsedTime(lastRead, now).TotalSeconds);
        }
        lastRead = now;
    }

    public void Dispose()
    {
        capture.DataAvailable -= OnData;
        capture.Dispose();
    }

    private void OnData(object? sender, WaveInEventArgs e)
    {
        var format = capture.WaveFormat;
        if (format.BitsPerSample != 32) { alive = false; return; } // the mixer always works in 32-bit float
        var samples = MemoryMarshal.Cast<byte, float>(e.Buffer.AsSpan(0, e.BytesRecorded));
        lock (gate)
        {
            for (int i = 0; i + format.Channels <= samples.Length; i += format.Channels)
            {
                float sum = 0;
                for (int c = 0; c < format.Channels; c++) sum += samples[i + c];
                analyzer.Add(sum / format.Channels);
            }
            lastSound = Stopwatch.GetTimestamp();
        }
    }

    private static string? DefaultDevice()
    {
        try
        {
            using var devices = new MMDeviceEnumerator();
            using var device = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return device.ID;
        }
        catch (COMException) { return null; }
    }
}
