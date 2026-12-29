using System.Diagnostics;
using Verse;

namespace RimPalette;

/// <summary>Opt-in, main-thread samples. No queries, object names or map data are recorded.</summary>
internal sealed class SessionMetrics
{
    private readonly List<double> times = new(64);
    private long start, bytes, allocated;
    private double opening;
    private int size;

    public void Begin()
    {
        bytes = GC.GetAllocatedBytesForCurrentThread();
        start = Stopwatch.GetTimestamp();
    }

    public void Opened(int count)
    {
        opening = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        size = count;
    }

    public void Filtered()
    {
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
        times.Add(ms);
    }

    public void Report()
    {
        times.Sort();
        double Percentile(double fraction) => times[(int)Math.Ceiling(fraction * times.Count) - 1];
        string message = $"[RimPalette] Initial discovery and index {opening:F3} ms for {size} commands.";
        if (times.Count != 0)
            message += $" {times.Count} filters, median {Percentile(.50):F3} ms, p95 {Percentile(.95):F3} ms," +
                $" p99 {Percentile(.99):F3} ms, {allocated / times.Count} B/filter.";
        Log.Message(message);
    }
}
