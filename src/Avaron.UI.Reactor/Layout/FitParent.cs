using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Layout;

namespace Avaron.UI.Reactor;

public sealed record FitParentOptions
{
    public static FitParentOptions Default { get; } = new();
    public TimeSpan Debounce { get; init; } = TimeSpan.FromMilliseconds(150);
    public TimeSpan Throttle { get; init; }
    public bool ScaleDuringResize { get; init; } = true;
}

public static partial class Factories
{
    public static Element FitParent(Func<double, double, Element> render, FitParentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(render);
        return Component<FitContent, FitSpec>(new(render, options ?? FitParentOptions.Default));
    }
}

internal sealed record FitSpec(Func<double, double, Element> Render, FitParentOptions Options);

internal sealed class FitContent : Component<FitSpec>
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private Size _observed;
    private Size _committed;
    private long _windowStart;
    private Action<Size>? _commit;
    private readonly ElementRef<Border> _viewport = TypedElementRef.Create<Border>();

    public override Element Render()
    {
        var (size, commit) = UseState(default(Size));
        _commit = commit;
        _committed = size;
        UseEffect(() =>
        {
            _timer.Tick += Tick;
            return () =>
            {
                _timer.Stop();
                _timer.Tick -= Tick;
                _commit = null;
            };
        });
        UseEffect(() =>
        {
            if (_viewport.Current is { IsLoaded: true } view)
                Observe(view.RenderSize, restart: true);
        }, Props.Options);
        Element? child = null;
        if (FitParentMath.IsUsableSize(size.Width, size.Height) && Props.Render(size.Width, size.Height) is { } content)
        {
            // A canvas measures to zero, so the last committed layout cannot inflate its parent.
            child = new FitCanvas(Factories.Border(content).Size(size.Width, size.Height));
        }
        return Factories.Border(child).Ref(_viewport).Set(view => view.ClipToBounds = true)
            .OnSizeChanged((_, e) => Observe(e.NewSize));
    }

    private void Tick(object? sender, EventArgs args) => Commit();

    private void Commit()
    {
        _timer.Stop();
        _windowStart = 0;
        if (_viewport.Current?.Child is Canvas canvas) canvas.RenderTransform = Transform.Identity;
        if (_observed != _committed && FitParentMath.IsUsableSize(_observed.Width, _observed.Height))
            _commit?.Invoke(_observed);
    }

    private void Observe(Size size, bool restart = false)
    {
        if (_commit is null || !restart && _observed == size) return;
        _observed = size;
        _timer.Stop();
        var canvas = _viewport.Current?.Child as Canvas;
        if (canvas is not null) canvas.RenderTransform = Transform.Identity;
        if (!FitParentMath.IsUsableSize(size.Width, size.Height) ||
            !FitParentMath.IsSignificantChange(_committed.Width, _committed.Height, size.Width, size.Height))
        {
            _windowStart = 0;
            return;
        }

        var options = Props.Options;
        var now = Environment.TickCount64;
        if (_windowStart == 0) _windowStart = now;
        var delay = FitParentMath.NextCommitDelay(FitParentMath.EffectiveDebounce(options.Debounce),
            FitParentMath.EffectiveThrottle(options.Throttle), 0, now - _windowStart);
        if (delay <= TimeSpan.Zero || _committed == default)
        {
            Commit();
            return;
        }
        if (canvas is not null && options.ScaleDuringResize &&
            FitParentMath.ComputeTransient(_committed.Width, _committed.Height, size.Width, size.Height) is { } t)
        {
            var matrix = Matrix.Identity;
            matrix.ScaleAt(t.Scale, t.Scale, t.CenterX, t.CenterY);
            matrix.Translate(t.TranslateX, t.TranslateY);
            canvas.RenderTransform = new MatrixTransform(matrix);
        }
        _timer.Interval = delay;
        _timer.Start();
    }

    private sealed record FitCanvas(Element Child) : WpfElement
    {
        public override IReadOnlyList<Element> Children => [Child];
        internal override FrameworkElement Create() => new Canvas();
        internal override void Patch(FrameworkElement control, Element? previous) => control.ClipToBounds = false;
    }
}
