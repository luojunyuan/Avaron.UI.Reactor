using System.Diagnostics;

namespace Avaron.UI.Reactor.Hosting;

public readonly struct RenderStats
{
    public double Fps { get; init; }
    public int RendersInWindow { get; init; }
    public long TotalRenders { get; init; }
    public double AvgTreeBuildMs { get; init; }
    public double AvgReconcileMs { get; init; }
    public double AvgEffectsMs { get; init; }
    public double AvgTotalMs { get; init; }
    public int LastDiffed { get; init; }
    public int LastSkipped { get; init; }
    public int LastCreated { get; init; }
    public int LastModified { get; init; }
}

internal sealed class RenderMeasurements
{
    private readonly Queue<(long End, double Build, double Reconcile, double Effects, double Total)> _samples = new();
    private long _total;

    internal RenderStats Record(long start, long built, long reconciled, long end,
        int diffed, int skipped, int created, int modified)
    {
        while (_samples.TryPeek(out var sample) && Stopwatch.GetElapsedTime(sample.End, end).TotalSeconds >= 1)
            _samples.Dequeue();
        _samples.Enqueue((end, Stopwatch.GetElapsedTime(start, built).TotalMilliseconds,
            Stopwatch.GetElapsedTime(built, reconciled).TotalMilliseconds,
            Stopwatch.GetElapsedTime(reconciled, end).TotalMilliseconds,
            Stopwatch.GetElapsedTime(start, end).TotalMilliseconds));
        return new()
        {
            Fps = _samples.Count,
            RendersInWindow = _samples.Count,
            TotalRenders = ++_total,
            AvgTreeBuildMs = _samples.Average(static sample => sample.Build),
            AvgReconcileMs = _samples.Average(static sample => sample.Reconcile),
            AvgEffectsMs = _samples.Average(static sample => sample.Effects),
            AvgTotalMs = _samples.Average(static sample => sample.Total),
            LastDiffed = diffed,
            LastSkipped = skipped,
            LastCreated = created,
            LastModified = modified
        };
    }
}
