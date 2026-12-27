using System.Windows;
using System.Diagnostics.Tracing;
using Avaron.UI.Reactor.Core;
using Avaron.UI.Reactor.Core.Diagnostics;
using Avaron.UI.Reactor.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Hosting;
using Microsoft.Extensions.Logging;

namespace Avaron.UI.Reactor;

/// <summary>
/// WPF content control that mounts a <see cref="Component"/> and reconciles its
/// element tree into native WPF controls.
/// </summary>
public class ReactorHost : ContentControl, IDisposable
{
    private readonly Reconciler _reconciler;
    private readonly ILogger? _logger;
    private readonly bool _windowHost;
    private Border? _publishedTarget;
    private FrameworkElement? _publishedRoot;
    private readonly RenderMeasurements _measurements = new();
    private RenderStats _stats;
    internal Reconciler NativeReconciler => _reconciler;
    public Reconciler Reconciler => _reconciler;
    /// <summary>Optional destination in an existing WPF layout. Applied on the next render.</summary>
    public Border? ContentTarget { get; set; }
    internal FrameworkElement? PublishedRoot => _publishedTarget is null
        ? Content as FrameworkElement
        : ReferenceEquals(_publishedTarget.Child, _publishedRoot) ? _publishedRoot : null;
    public ref readonly RenderStats Stats => ref _stats;
    public RenderErrorHandler? RenderErrorHandler { get; set; }
    public RenderErrorHandler? EffectiveRenderErrorHandler => RenderErrorHandler ?? ReactorApp.DefaultRenderErrorHandler;
    internal Window? DiagnosticWindow => _attachedWindow ?? System.Windows.Window.GetWindow(this);
    internal string? RenderFunctionName => (_component as RenderRoot)?.Name;
    internal SourceLocation? MountSite { get; private set; }
    private readonly Dictionary<object, object?> _providedContextValues = new(ReferenceEqualityComparer.Instance);
    private Component? _component;
    private RenderContext? _context;
    private bool _rootPending;
    private bool _renderQueued;
    private Animation.AnimationScope.Batch? _pendingAnimation;
    private bool _isRendering;
    private bool _isDisposed;

    public ReactorHost() : this(logger: null) { }

    private protected ReactorHost(ILogger? logger)
    {
        _logger = logger ?? ReactorApp.AppLogger;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
        _reconciler = new Reconciler(Dispatch, () => QueueRender(root: false), _logger);
    }

    public ReactorHost(Component component) : this() => Mount(component);

    public ReactorHost(Window window, ILogger? logger = null) : this(logger)
    {
        ArgumentNullException.ThrowIfNull(window);
        _windowHost = true;
        // The initializer can select a target within an existing window layout.
        if (window.Content is null) window.Content = this;
        SetHostWindow(window);
    }

    private void Publish(FrameworkElement root)
    {
        var target = ContentTarget;
        if (!ReferenceEquals(target, _publishedTarget)) ReleasePublishedRoot();
        if (target is null)
        {
            if (_windowHost && _attachedWindow is { } window && !ReferenceEquals(window.Content, this))
                window.Content = this;
            Content = root;
        }
        else target.Child = root;
        _publishedTarget = target;
        _publishedRoot = root;
    }

    private void ReleasePublishedRoot()
    {
        // Another host or the embedding application may already have replaced the child.
        if (_publishedTarget is { } target && ReferenceEquals(target.Child, _publishedRoot))
            target.Child = null;
        if (ReferenceEquals(Content, _publishedRoot)) Content = null;
        _publishedTarget = null;
        _publishedRoot = null;
    }

    private void OnWindowClosed(object? sender, EventArgs e) => Dispose();
    private Window? _attachedWindow;
    private EventHandler? _windowActivated;
    private EventHandler? _windowDeactivated;
    internal WindowPersistedScope WindowScope { get; } = new();
    internal static readonly Context<ReactorHost?> HostContext = new(null);
    public Window Window => _attachedWindow ?? System.Windows.Window.GetWindow(this)
        ?? throw new InvalidOperationException("The host is not attached to a window.");
    public ReactorWindow? OwningWindow { get; internal set; }
    public Action<double, double, double>? OnRenderComplete { get; set; }
    public bool IsIdle => !_renderQueued && !_isRendering && !_rootPending;

    internal void SetHostWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (ReferenceEquals(_attachedWindow, window)) return;
        if (_attachedWindow is not null)
        {
            _attachedWindow.Closed -= OnWindowClosed;
            if (_windowActivated is not null) _attachedWindow.Activated -= _windowActivated;
            if (_windowDeactivated is not null) _attachedWindow.Deactivated -= _windowDeactivated;
        }

        _attachedWindow = window;
        window.Closed += OnWindowClosed;
        var service = AppContexts.FocusRevalidation.DefaultValue;
        if (service is null) return;

        _windowActivated = (_, _) => service.OnWindowActivated(WindowActivationState.CodeActivated);
        _windowDeactivated = (_, _) => service.OnWindowActivated(WindowActivationState.Deactivated);
        window.Activated += _windowActivated;
        window.Deactivated += _windowDeactivated;
    }

    protected override void OnVisualParentChanged(DependencyObject oldParent)
    {
        base.OnVisualParentChanged(oldParent);
        if (!_isDisposed && Window.GetWindow(this) is { } window && !ReferenceEquals(_attachedWindow, window))
            SetHostWindow(window);
    }
    public virtual void Mount(Func<RenderContext, Element> renderFunc) =>
        Mount(new RenderRoot(renderFunc ?? throw new ArgumentNullException(nameof(renderFunc))));

    private sealed class RenderRoot(Func<RenderContext, Element> render) : Component
    {
        internal string Name => render.Method.Name;
        public override Element Render() => render(HookContext);
    }

    public async Task WaitForIdleAsync(int maxYields = 50)
    {
        if (maxYields < 1) throw new ArgumentOutOfRangeException(nameof(maxYields));
        for (var i = 0; i < maxYields; i++)
        {
            await Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.ApplicationIdle);
            if (IsIdle) return;
        }
        throw new TimeoutException($"Host did not become idle after {maxYields} dispatcher turns.");
    }

    /// <summary>The currently mounted root component, if any.</summary>
    public Component? RootComponent => _component;

    /// <summary>Provides a value to the mounted root component's <see cref="Component.UseContext{T}(Context{T})"/> hook.</summary>
    public void ProvideContext<T>(Context<T> context, T value)
    {
        ArgumentNullException.ThrowIfNull(context);
        Dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        _providedContextValues[context] = value;
        _context?.SetContextValue(context, value);
        if (_component is not null)
        {
            RequestRender();
        }
    }

    /// <summary>Removes a provided value so the context's default is used on the next render.</summary>
    public bool RemoveContext<T>(Context<T> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (!_providedContextValues.Remove(context))
        {
            return false;
        }

        _context?.RemoveContextValue(context);
        if (_component is not null)
        {
            RequestRender();
        }

        return true;
    }

    /// <summary>Mounts a component. Call this method on the WPF dispatcher thread.</summary>
    public virtual void Mount(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        Dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (ReferenceEquals(_component, component))
        {
            RequestRender();
            return;
        }
        UnmountCurrent();
        _component = component;
        MountSite = ReactorSourceMap.MountLocation;
        ReactorDiagnostics.RegisterHost(this);
        _context = new RenderContext(Dispatch, RequestRender);
        _context.SetContextValue(HostContext, this);
        foreach (var (context, value) in _providedContextValues)
        {
            _context.SetContextValue(context, value);
        }
        component.Attach(_context);
        RenderNow(root: true);
    }

    public virtual void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        Dispatcher.VerifyAccess();
        _isDisposed = true;
        UnmountCurrent();
        _reconciler.Dispose();
        if (_attachedWindow is not null)
        {
            _attachedWindow.Closed -= OnWindowClosed;
            if (_windowActivated is not null) _attachedWindow.Activated -= _windowActivated;
            if (_windowDeactivated is not null) _attachedWindow.Deactivated -= _windowDeactivated;
        }
        _windowActivated = null;
        _windowDeactivated = null;
        _attachedWindow = null;
        WindowScope.Dispose();
    }

    private void Dispatch(Action action)
    {
        if (_isDisposed || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        if (Dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, action);
        }
    }

    internal void RefreshThemeResources() => Dispatch(() =>
    {
        if (_isDisposed || _component is null) return;
        _reconciler.InvalidateThemeConsumers();
        RequestRender();
    });

    private void RequestRender() => QueueRender(root: true);

    private void QueueRender(bool root)
    {
        // Requests from hooks are dispatched to this UI thread. Root and child
        // state changes in the same turn should share a single commit.
        if (!Dispatcher.CheckAccess())
        {
            Dispatch(() => QueueRender(root));
            return;
        }
        if (_isDisposed || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;
        _rootPending |= root;
        if (Animation.AnimationScope.Active is { } batch && !ReferenceEquals(batch, _pendingAnimation))
        {
            _pendingAnimation?.Complete();
            _pendingAnimation = batch;
            batch.Retain();
        }
        if (_renderQueued)
            return;
        _renderQueued = true;
        var mounted = _context;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
        {
            if (mounted != _context || _isDisposed)
                return;
            _renderQueued = false;
            var renderRoot = _rootPending;
            _rootPending = false;
            var animation = _pendingAnimation;
            _pendingAnimation = null;
            if (animation is null) RenderNow(renderRoot);
            else
            {
                try { animation.Run(() => RenderNow(renderRoot)); }
                finally { animation.Complete(); }
            }
        }));
    }

    private void RenderNow(bool root)
    {
        if (_component is null || _context is null || _isDisposed)
            return;
        if (_isRendering)
        {
            QueueRender(root);
            return;
        }
        _isRendering = true;
        var phase = RenderErrorSource.RootRender;
        _reconciler.BeginDiagnosticPass();
        try
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            var built = start;
            if (root)
            {
                using var renderScope = _context.EnterRenderScope();
                _context.BeginRender();
                try
                {
                    var element = _component.Render();
                    _context.EndRender();
                    built = System.Diagnostics.Stopwatch.GetTimestamp();
                    phase = RenderErrorSource.Reconcile;
                    Publish(_reconciler.Reconcile(element, _context));
                }
                catch
                {
                    _context.AbortRender();
                    throw;
                }
            }
            else
            {
                phase = RenderErrorSource.Reconcile;
                Publish(_reconciler.ReconcileDirty());
            }
            var reconciled = System.Diagnostics.Stopwatch.GetTimestamp();
            ReactorDiagnostics.RecordComponent(this, _component, _context, true);
            if (PublishedRoot is UIElement control)
                ReactorDiagnostics.RecordComponent(control, _component, _context, true);
            phase = RenderErrorSource.Effects;
            _reconciler.CommitEffects();
            if (root) _context.CommitEffects();
            _stats = _measurements.Record(start, built, reconciled, System.Diagnostics.Stopwatch.GetTimestamp(),
                _reconciler.Diffed, _reconciler.Skipped, _reconciler.Created, _reconciler.Modified);
            ReactorTrace.Publish(2, "RenderStop", EventLevel.Informational, (EventKeywords)1,
                [_stats.TotalRenders, _stats.LastDiffed, _stats.LastCreated], ["totalRenders", "diffed", "created"]);
            OnRenderComplete?.Invoke(System.Diagnostics.Stopwatch.GetElapsedTime(start, built).TotalMilliseconds,
                System.Diagnostics.Stopwatch.GetElapsedTime(built, reconciled).TotalMilliseconds,
                System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        catch (Exception exception)
        {
            var nested = _reconciler.LastError;
            var error = nested is not null && ReferenceEquals(nested.Exception, exception)
                ? nested : new RenderError(exception, phase, _component?.GetType().Name, true);
            if (!DispatchRenderError(error, out var fallback)) throw;
            if (fallback is not null && !_isDisposed)
                Publish(_reconciler.Reconcile(fallback, _context));
        }
        finally
        {
            _isRendering = false;
        }
    }

    private bool DispatchRenderError(RenderError error, out Element? fallback)
    {
        _logger?.LogError(error.Exception, "Reactor {Source} failed for {ComponentName}",
            error.Source, error.ComponentName);
        ReactorTrace.Publish(19, "RenderError", EventLevel.Error, (EventKeywords)1,
            [error.ComponentName, error.Exception.GetType().Name, error.Source.ToString()],
            ["componentName", "exceptionType", "message"]);
        var handler = EffectiveRenderErrorHandler;
        fallback = handler?.Invoke(error);
        return handler is not null && !error.IsPropagationRequested;
    }

    internal void UnmountCurrent()
    {
        _renderQueued = _rootPending = false;
        _pendingAnimation?.Complete();
        _pendingAnimation = null;
        ReleasePublishedRoot();
        // Release nested component contexts before the root context so child
        // cleanups run before the host's final root cleanup.
        ReactorDiagnostics.Release(this);
        ReactorDiagnostics.UnregisterHost(this);
        var failures = new List<Exception>();
        try { _reconciler.Reset(); }
        catch (Exception failure) { failures.Add(failure); }
        try { _context?.Dispose(); }
        catch (Exception failure) { failures.Add(failure); }
        var componentName = _component?.GetType().Name;
        _component?.Detach();
        _context = null;
        _component = null;
        MountSite = null;
        foreach (var failure in failures)
            if (!DispatchRenderError(new(failure, RenderErrorSource.Cleanup, componentName, true), out _))
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
    }
}
