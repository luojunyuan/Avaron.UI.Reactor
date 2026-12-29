using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;
using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Advanced.Win2D;

public sealed class CanvasDrawingSession
{
    internal CanvasDrawingSession(DrawingContext context) => Context = context;
    public DrawingContext Context { get; }
    public void DrawLine(Point start, Point end, Brush brush, double strokeWidth = 1) => Context.DrawLine(new Pen(brush, strokeWidth), start, end);
    public void DrawLine(double x1, double y1, double x2, double y2, Brush brush, double strokeWidth = 1) => DrawLine(new Point(x1, y1), new Point(x2, y2), brush, strokeWidth);
    public void FillRectangle(Brush brush, Rect rect) => Context.DrawRectangle(brush, null, rect);
    public void FillCircle(Brush brush, Point center, double radius) => Context.DrawEllipse(brush, null, center, radius, radius);
    public void DrawEllipse(Brush brush, Pen? pen, Point center, double radiusX, double radiusY) => Context.DrawEllipse(brush, pen, center, radiusX, radiusY);
    public void DrawText(string text, Point origin, Brush brush, double fontSize = 12)
    {
        var formatted = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), fontSize, brush, 1.0);
        Context.DrawText(formatted, origin);
    }
}

public sealed class CanvasDrawEventArgs : EventArgs
{
    internal CanvasDrawEventArgs(CanvasDrawingSession drawingSession, Size size) { DrawingSession = drawingSession; Size = size; }
    public CanvasDrawingSession DrawingSession { get; }
    public Size Size { get; }
}
public sealed class CanvasAnimatedUpdateEventArgs : EventArgs
{
    internal CanvasAnimatedUpdateEventArgs(TimeSpan elapsedTime) => ElapsedTime = elapsedTime;
    public TimeSpan ElapsedTime { get; }
}
public sealed class CanvasAnimatedDrawEventArgs : EventArgs
{
    internal CanvasAnimatedDrawEventArgs(CanvasDrawingSession drawingSession, Size size) { DrawingSession = drawingSession; Size = size; }
    public CanvasDrawingSession DrawingSession { get; }
    public Size Size { get; }
}

public class CanvasControl : FrameworkElement
{
    private EventHandler<CanvasDrawEventArgs>? _elementDrawHandler;
    private EventHandler? _elementResourcesHandler;
    private Task _resourcesReady = Task.CompletedTask;
    private bool _resourcesStarted;
    private int _resourceContinuationScheduled;
    public event EventHandler<CanvasDrawEventArgs>? Draw;
    public event EventHandler? CreateResources;
    public Color ClearColor { get; set; } = Colors.Transparent;
    public bool UseSharedDevice { get; set; }
    public object? RedrawKey { get; set; }
    public void Invalidate() => InvalidateVisual();
    public Task EnsureResourcesAsync()
    {
        if (_resourcesStarted) return _resourcesReady;
        _resourcesStarted = true;
        try
        {
            CreateResources?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception error)
        {
            _resourcesReady = Task.FromException(error);
        }
        return _resourcesReady;
    }
    internal void SetElementDrawHandler(Action<CanvasDrawEventArgs>? callback)
    {
        if (_elementDrawHandler is not null) Draw -= _elementDrawHandler;
        _elementDrawHandler = callback is null ? null : (_, args) => callback(args);
        if (_elementDrawHandler is not null) Draw += _elementDrawHandler;
    }
    internal void SetElementResourcesHandler(Func<Task>? callback)
    {
        if (_elementResourcesHandler is not null) CreateResources -= _elementResourcesHandler;
        _elementResourcesHandler = callback is null ? null : (_, _) =>
        {
            try
            {
                _resourcesReady = callback() ?? Task.CompletedTask;
            }
            catch (Exception error)
            {
                _resourcesReady = Task.FromException(error);
            }
        };
        if (_elementResourcesHandler is not null) CreateResources += _elementResourcesHandler;
    }
    internal virtual void ClearElementHandlers()
    {
        SetElementDrawHandler(null);
        SetElementResourcesHandler(null);
        _resourcesStarted = false;
        _resourcesReady = Task.CompletedTask;
        Interlocked.Exchange(ref _resourceContinuationScheduled, 0);
    }
    protected bool PrepareDraw()
    {
        var ready = EnsureResourcesAsync();
        if (ready.IsCompleted)
        {
            // Failed resources are visible through EnsureResourcesAsync. Never
            // call a drawing callback that relies on an unavailable resource.
            _ = ready.Exception;
            return ready.IsCompletedSuccessfully;
        }
        if (Interlocked.Exchange(ref _resourceContinuationScheduled, 1) == 0)
        {
            _ = ready.ContinueWith(static (task, state) =>
            {
                var canvas = (CanvasControl)state!;
                _ = task.Exception;
                Interlocked.Exchange(ref canvas._resourceContinuationScheduled, 0);
                if (!canvas.Dispatcher.HasShutdownStarted)
                    canvas.Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(canvas.Invalidate));
            }, this, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
        return false;
    }
    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (!PrepareDraw()) return;
        drawingContext.DrawRectangle(new SolidColorBrush(ClearColor), null, new Rect(RenderSize));
        Draw?.Invoke(this, new CanvasDrawEventArgs(new CanvasDrawingSession(drawingContext), RenderSize));
    }
}

public sealed class CanvasAnimatedControl : CanvasControl
{
    private DateTime _last = DateTime.UtcNow;
    private bool _renderingAttached;
    private EventHandler<CanvasAnimatedUpdateEventArgs>? _elementUpdateHandler;
    private EventHandler<CanvasAnimatedDrawEventArgs>? _elementAnimatedDrawHandler;
    public event EventHandler<CanvasAnimatedUpdateEventArgs>? Update;
    public event EventHandler<CanvasAnimatedDrawEventArgs>? AnimatedDraw;
    public TimeSpan TargetElapsedTime { get; set; } = TimeSpan.FromMilliseconds(16.667);
    public bool Paused { get; set; }
    public object? DrawState { get; set; }
    public CanvasAnimatedControl()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        AttachRendering();
    }
    private void AttachRendering()
    {
        if (_renderingAttached) return;
        CompositionTarget.Rendering += OnRendering;
        _renderingAttached = true;
    }
    private void DetachRendering()
    {
        if (!_renderingAttached) return;
        CompositionTarget.Rendering -= OnRendering;
        _renderingAttached = false;
    }
    private void OnLoaded(object sender, RoutedEventArgs e) => AttachRendering();
    private void OnUnloaded(object sender, RoutedEventArgs e) => DetachRendering();
    internal void SetElementAnimatedHandlers(Action<CanvasAnimatedUpdateEventArgs>? update, Action<CanvasAnimatedDrawEventArgs>? draw)
    {
        AttachRendering();
        if (_elementUpdateHandler is not null) Update -= _elementUpdateHandler;
        if (_elementAnimatedDrawHandler is not null) AnimatedDraw -= _elementAnimatedDrawHandler;
        _elementUpdateHandler = update is null ? null : (_, args) => update(args);
        _elementAnimatedDrawHandler = draw is null ? null : (_, args) => draw(args);
        if (_elementUpdateHandler is not null) Update += _elementUpdateHandler;
        if (_elementAnimatedDrawHandler is not null) AnimatedDraw += _elementAnimatedDrawHandler;
    }
    internal override void ClearElementHandlers()
    {
        base.ClearElementHandlers();
        SetElementAnimatedHandlers(null, null);
        DetachRendering();
    }
    private void OnRendering(object? sender, EventArgs e)
    {
        if (!IsVisible || Paused || !PrepareDraw()) return;
        var now = DateTime.UtcNow; var elapsed = now - _last;
        if (elapsed < TargetElapsedTime) return;
        _last = now;
        Update?.Invoke(this, new CanvasAnimatedUpdateEventArgs(elapsed));
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext drawingContext)
    {
        if (!PrepareDraw()) return;
        drawingContext.DrawRectangle(new SolidColorBrush(ClearColor), null, new Rect(RenderSize));
        AnimatedDraw?.Invoke(this, new CanvasAnimatedDrawEventArgs(new CanvasDrawingSession(drawingContext), RenderSize));
    }
}

public sealed class CanvasVirtualControl : CanvasControl
{
    private EventHandler<IReadOnlyList<Rect>>? _elementRegionInvalidatedHandler;
    private readonly List<Rect> _pendingRegions = [];
    public event EventHandler<IReadOnlyList<Rect>>? RegionsInvalidated;
    public Size ContentSize { get; set; } = new(800, 600);
    public Action<CanvasDrawingSession, Rect>? RegionDraw { get; set; }
    internal override void ClearElementHandlers()
    {
        base.ClearElementHandlers();
        RegionDraw = null;
        SetElementRegionInvalidatedHandler(null);
        _pendingRegions.Clear();
    }
    internal void SetElementRegionInvalidatedHandler(Action<IReadOnlyList<Rect>>? callback)
    {
        if (_elementRegionInvalidatedHandler is not null)
            RegionsInvalidated -= _elementRegionInvalidatedHandler;
        _elementRegionInvalidatedHandler = callback is null ? null : (_, regions) => callback(regions);
        if (_elementRegionInvalidatedHandler is not null)
            RegionsInvalidated += _elementRegionInvalidatedHandler;
    }
    internal void QueueInvalidatedRegions(IReadOnlyList<Rect> regions) => _pendingRegions.AddRange(regions);
    public void Invalidate(Rect region)
    {
        var regions = new[] { region };
        if (_elementRegionInvalidatedHandler is null)
            QueueInvalidatedRegions(regions);
        RegionsInvalidated?.Invoke(this, regions);
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext drawingContext)
    {
        if (!PrepareDraw()) return;
        drawingContext.DrawRectangle(new SolidColorBrush(ClearColor), null, new Rect(RenderSize));
        var pending = _pendingRegions.Count == 0 ? null : _pendingRegions.ToArray();
        _pendingRegions.Clear();
        if (RegionDraw is not { } draw) return;
        var session = new CanvasDrawingSession(drawingContext);
        if (pending is null)
        {
            draw(session, new Rect(RenderSize));
            return;
        }

        foreach (var region in pending)
            draw(session, region);
    }
}

public sealed record Win2DCanvasElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Action<CanvasDrawingSession, CanvasDrawEventArgs>? OnDraw { get; init; }
    public Func<CanvasControl, Task>? OnCreateResources { get; init; }
    public Color ClearColor { get; init; } = Colors.Transparent;
    public bool UseSharedDevice { get; init; }
    public object? RedrawKey { get; init; }
    public Action<CanvasControl>[] Setters { get; init; } = [];
    internal override FrameworkElement Create() => new CanvasControl();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var canvas = (CanvasControl)control;
        if (previous is Win2DCanvasElement old)
        {
            Win2DSharedDeviceGuard.EnsureUseSharedDeviceUnchanged(old.UseSharedDevice, UseSharedDevice);
            if (!Equals(old.RedrawKey, RedrawKey)) canvas.Invalidate();
        }
        canvas.ClearColor = ClearColor; canvas.UseSharedDevice = UseSharedDevice; canvas.RedrawKey = RedrawKey;
        foreach (var setter in Setters) setter(canvas);
        canvas.SetElementDrawHandler(OnDraw is null ? null : args => OnDraw(args.DrawingSession, args));
        canvas.SetElementResourcesHandler(OnCreateResources is null ? null : () => OnCreateResources(canvas));
        if (OnCreateResources is not null && previous is null) _ = canvas.EnsureResourcesAsync();
    }
    internal override void Release(FrameworkElement control) => ((CanvasControl)control).ClearElementHandlers();
}

public sealed record Win2DAnimatedCanvasElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Action<CanvasAnimatedUpdateEventArgs, object?>? OnUpdate { get; init; }
    public Action<CanvasDrawingSession, CanvasAnimatedDrawEventArgs, object?>? OnDraw { get; init; }
    public Func<CanvasAnimatedControl, Task>? OnCreateResources { get; init; }
    public TimeSpan TargetElapsedTime { get; init; } = TimeSpan.FromTicks(166_667);
    public bool IsPaused { get; init; }
    public object? DrawState { get; init; }
    public Color ClearColor { get; init; } = Colors.Transparent;
    public bool UseSharedDevice { get; init; }
    public Action<CanvasAnimatedControl>[] Setters { get; init; } = [];
    internal override FrameworkElement Create() => new CanvasAnimatedControl();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var canvas = (CanvasAnimatedControl)control;
        if (previous is Win2DAnimatedCanvasElement old)
            Win2DSharedDeviceGuard.EnsureUseSharedDeviceUnchanged(old.UseSharedDevice, UseSharedDevice);
        canvas.ClearColor = ClearColor; canvas.UseSharedDevice = UseSharedDevice; canvas.TargetElapsedTime = TargetElapsedTime; canvas.Paused = IsPaused; canvas.DrawState = DrawState;
        foreach (var setter in Setters) setter(canvas);
        canvas.SetElementAnimatedHandlers(IsPaused || OnUpdate is null ? null : args => OnUpdate(args, DrawState), OnDraw is null ? null : args => OnDraw(args.DrawingSession, args, DrawState));
        canvas.SetElementResourcesHandler(OnCreateResources is null ? null : () => OnCreateResources(canvas));
        if (OnCreateResources is not null && previous is null) _ = canvas.EnsureResourcesAsync();
    }
    internal override void Release(FrameworkElement control) => ((CanvasAnimatedControl)control).ClearElementHandlers();
}

public sealed record Win2DVirtualCanvasElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Action<CanvasDrawingSession, Rect>? OnRegionDraw { get; init; }
    public Func<CanvasVirtualControl, Task>? OnCreateResources { get; init; }
    public Size ContentSize { get; init; } = new(800, 600);
    public bool UseSharedDevice { get; init; }
    public IReadOnlyList<Rect>? InvalidateRegions { get; init; }
    public Action<CanvasVirtualControl>[] Setters { get; init; } = [];
    internal override FrameworkElement Create() => new CanvasVirtualControl();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var canvas = (CanvasVirtualControl)control;
        if (previous is Win2DVirtualCanvasElement previousVirtual)
            Win2DSharedDeviceGuard.EnsureUseSharedDeviceUnchanged(previousVirtual.UseSharedDevice, UseSharedDevice);
        canvas.ContentSize = ContentSize; canvas.UseSharedDevice = UseSharedDevice; canvas.RegionDraw = OnRegionDraw;
        foreach (var setter in Setters) setter(canvas);
        canvas.SetElementResourcesHandler(OnCreateResources is null ? null : () => OnCreateResources(canvas));
        if (OnCreateResources is not null && previous is null) _ = canvas.EnsureResourcesAsync();
        if (InvalidateRegions is { } regions &&
            (previous is not Win2DVirtualCanvasElement old || !ReferenceEquals(old.InvalidateRegions, InvalidateRegions)))
            foreach (var region in regions) canvas.Invalidate(region);
    }
    internal override void Release(FrameworkElement control) => ((CanvasVirtualControl)control).ClearElementHandlers();
}
