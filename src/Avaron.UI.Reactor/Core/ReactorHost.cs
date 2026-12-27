using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Avaron.UI.Reactor;

/// <summary>
/// WPF content control that mounts a <see cref="Component"/> and reconciles its
/// element tree into native WPF controls.
/// </summary>
public sealed class ReactorHost : ContentControl, IDisposable
{
    private readonly Reconciler _reconciler;
    private readonly Dictionary<object, object?> _providedContextValues = new(ReferenceEqualityComparer.Instance);
    private Component? _component;
    private RenderContext? _context;
    private bool _rootPending;
    private bool _renderQueued;
    private bool _isRendering;
    private bool _isDisposed;

    public ReactorHost()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
        _reconciler = new Reconciler(Dispatch, () => QueueRender(root: false));
    }

    public ReactorHost(Component component) : this() => Mount(component);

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
        _reconciler.UpdateContext(context, value, remove: false);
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
        _reconciler.UpdateContext(context, value: null, remove: true);
        if (_component is not null)
        {
            RequestRender();
        }

        return true;
    }

    /// <summary>Mounts a component. Call this method on the WPF dispatcher thread.</summary>
    public void Mount(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        Dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        UnmountCurrent();
        _component = component;
        _context = new RenderContext(Dispatch, RequestRender);
        foreach (var (context, value) in _providedContextValues)
        {
            _context.SetContextValue(context, value);
        }
        component.Attach(_context);
        RenderNow(root: true);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        Dispatcher.VerifyAccess();
        _isDisposed = true;
        UnmountCurrent();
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
            RenderNow(renderRoot);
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
        try
        {
            if (root)
            {
                _context.BeginRender();
                try
                {
                    var element = _component.Render();
                    _context.EndRender();
                    Content = _reconciler.Reconcile(element, _context);
                }
                catch
                {
                    _context.AbortRender();
                    throw;
                }
            }
            else
            {
                Content = _reconciler.ReconcileDirty();
            }
            _reconciler.CommitEffects();
            if (root) _context.CommitEffects();
        }
        finally
        {
            _isRendering = false;
        }
    }

    private void UnmountCurrent()
    {
        _renderQueued = _rootPending = false;
        Content = null;
        // Release nested component contexts before the root context so child
        // cleanups run before the host's final root cleanup.
        _reconciler.Reset();
        _context?.Dispose();
        _component?.Detach();
        _context = null;
        _component = null;
    }
}
