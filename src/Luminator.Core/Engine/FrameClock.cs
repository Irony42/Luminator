using System.Diagnostics;

namespace Luminator.Core.Engine;

/// <summary>Gives a regular beat to the frames.</summary>
internal sealed class FrameClock(int framesPerSecond, WaitHandle wakeUp) : IDisposable
{
    private readonly PreciseTimer timer = new(wakeUp);
    private readonly double period = 1000.0 / framesPerSecond;
    private readonly Stopwatch watch = Stopwatch.StartNew();
    private double next;

    /// <summary>Waits until the next frame is due, or until something wakes the thread up.</summary>
    public void Wait()
    {
        double now = watch.Elapsed.TotalMilliseconds;
        next += period;
        if (next < now) next = now; // late: do not try to catch up
        else timer.Wait(next - now);
    }

    public void Dispose() => timer.Dispose();
}
