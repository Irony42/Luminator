using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Luminator.Core.Engine;

/// <summary>
/// Waits for the next frame with about 1 ms of precision. A plain Sleep is rounded up to 15.6 ms, and
/// Windows 11 ignores timeBeginPeriod for a program without a visible window.
/// </summary>
internal sealed class FrameClock : IDisposable
{
    private readonly EventWaitHandle timer;
    private readonly WaitHandle[] handles;
    private readonly double period;
    private readonly Stopwatch watch = Stopwatch.StartNew();
    private double next;

    public FrameClock(int framesPerSecond, WaitHandle wakeUp)
    {
        period = 1000.0 / framesPerSecond;
        const uint highResolution = 2, allAccess = 0x1F0003;
        var handle = CreateWaitableTimerExW(0, null, highResolution, allAccess);
        if (handle.IsInvalid) throw new Win32Exception();
        timer = new EventWaitHandle(false, EventResetMode.AutoReset) { SafeWaitHandle = handle };
        handles = [wakeUp, timer];
    }

    /// <summary>Waits until the next frame is due, or until something wakes the thread up.</summary>
    public void Wait()
    {
        double now = watch.Elapsed.TotalMilliseconds;
        next += period;
        if (next < now) { next = now; return; } // late: do not try to catch up
        long due = -(long)((next - now) * 10_000);
        if (due == 0) return;
        if (!SetWaitableTimer(timer.SafeWaitHandle, ref due, 0, 0, 0, false)) throw new Win32Exception();
        WaitHandle.WaitAny(handles);
    }

    public void Dispose() => timer.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint security, string? name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, nint completion, nint argument, bool resume);
}
