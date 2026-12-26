using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Luminator.Core.Engine;

/// <summary>
/// Waits with about half a millisecond of precision. A plain Sleep is rounded up to 15.6 ms, and Windows 11
/// ignores timeBeginPeriod for a program without a visible window.
/// </summary>
internal sealed class PreciseTimer : IDisposable
{
    private readonly EventWaitHandle timer;
    private readonly WaitHandle[] handles;

    /// <param name="wakeUp">Ends a wait early.</param>
    public PreciseTimer(WaitHandle? wakeUp = null)
    {
        const uint highResolution = 2, allAccess = 0x1F0003;
        var handle = CreateWaitableTimerExW(0, null, highResolution, allAccess);
        if (handle.IsInvalid) throw new Win32Exception();
        timer = new EventWaitHandle(false, EventResetMode.AutoReset);
        timer.SafeWaitHandle.Dispose();
        timer.SafeWaitHandle = handle;
        handles = wakeUp is null ? [timer] : [wakeUp, timer];
    }

    public void Wait(double milliseconds)
    {
        long due = -(long)(milliseconds * 10_000);
        if (due >= 0) return;
        if (!SetWaitableTimer(timer.SafeWaitHandle, ref due, 0, 0, 0, false)) throw new Win32Exception();
        WaitHandle.WaitAny(handles);
    }

    public void Dispose() => timer.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint security, string? name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, nint completion, nint argument, bool resume);
}
