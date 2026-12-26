using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Luminator.Core.Keyboard;

public interface ISynapseHold
{
    void Take();
    void Release();
}

/// <summary>
/// Keeps Synapse from drawing its own effect while Luminator writes to the keys: Synapse steps back as soon
/// as an application opens a Chroma SDK session, even one that sends nothing. It takes the keyboard back
/// when the session closes, or when the process ends.
/// </summary>
public sealed class SynapseHold : ISynapseHold
{
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(5); // Synapse may start after us

    private bool held, missing;
    private long lastTry;

    public void Take()
    {
        if (held || missing || (lastTry != 0 && Stopwatch.GetElapsedTime(lastTry) < Retry)) return;
        lastTry = Stopwatch.GetTimestamp();
        try { held = Init() == 0; }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { missing = true; } // no Synapse, nothing to hold
    }

    public void Release()
    {
        lastTry = 0;
        if (!held) return;
        held = false;
        _ = UnInit();
    }

    [DllImport("RzChromaSDK64.dll", CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int Init();
    [DllImport("RzChromaSDK64.dll", CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int UnInit();
}
