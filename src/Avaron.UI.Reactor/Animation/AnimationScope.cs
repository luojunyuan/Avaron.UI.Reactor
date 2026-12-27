using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Avaron.UI.Reactor.Animation;

/// <summary>A dispatcher-bound animation scope that also flows through queued Reactor renders.</summary>
public static class AnimationScope
{
    [ThreadStatic] private static Batch? _current;
    internal static Batch? Active => _current;
    public static Curve? Current => _current?.Curve;
    public static bool HasScope => _current is not null;

    public static void WithAnimation(Curve? curve, Action action)
    {
        var batch = new Batch(curve);
        try { batch.Run(action); }
        finally { batch.Complete(); }
    }

    public static Task WithAnimationAsync(Curve? curve, Action action)
    {
        var batch = new Batch(curve);
        try { batch.Run(action); }
        finally { batch.Complete(); }
        return batch.Finished;
    }

    internal sealed class Batch(Curve? curve)
    {
        private int _pending = 1;
        private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Curve? Curve => curve;
        internal Task Finished => _done.Task;
        internal void Retain() => _pending++;
        internal void Complete()
        {
            if (--_pending == 0) _done.TrySetResult();
        }

        internal void Run(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            var previous = _current;
            _current = this;
            try { action(); }
            finally { _current = previous; }
        }
    }

    internal static void Track(DoubleAnimation animation)
    {
        if (_current is not { } batch || !animation.Duration.HasTimeSpan) return;
        batch.Retain();
        // A replacement animation can remove the previous clock without firing Completed.
        var fallback = new DispatcherTimer { Interval = animation.Duration.TimeSpan + TimeSpan.FromMilliseconds(50) };
        var done = false;
        void Finish(object? sender, EventArgs args)
        {
            if (done) return;
            done = true;
            fallback.Stop();
            fallback.Tick -= Finish;
            batch.Complete();
        }
        animation.Completed += Finish;
        fallback.Tick += Finish;
        fallback.Start();
    }
}
