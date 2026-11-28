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
    private readonly Reconciler _reconciler = new();
    private readonly Dictionary<object, object?> _providedContextValues = new(ReferenceEqualityComparer.Instance);
    private Component? _component;
    private RenderContext? _context;
    private int _renderQueued;
    private bool _isRendering;
    private bool _renderAgain;
    private bool _isDisposed;

    public ReactorHost()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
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
        RenderNow();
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

    private void RequestRender()
    {
        if (_isDisposed || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished ||
            Interlocked.Exchange(ref _renderQueued, 1) != 0)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
        {
            Interlocked.Exchange(ref _renderQueued, 0);
            if (_isDisposed || _component is null)
            {
                return;
            }

            if (_isRendering)
            {
                _renderAgain = true;
                return;
            }

            RenderNow();
        }));
    }

    private void RenderNow()
    {
        if (_component is null || _context is null || _isDisposed)
        {
            return;
        }

        if (_isRendering)
        {
            _renderAgain = true;
            return;
        }

        _isRendering = true;
        try
        {
            do
            {
                _renderAgain = false;
                _context.BeginRender();
                try
                {
                    var element = _component.Render();
                    _context.EndRender();
                    Content = _reconciler.Reconcile(element);
                    _context.CommitEffects();
                }
                catch
                {
                    _context.AbortRender();
                    throw;
                }
            }
            while (_renderAgain);
        }
        finally
        {
            _isRendering = false;
        }
    }

    private void UnmountCurrent()
    {
        Content = null;
        _context?.Dispose();
        _component?.Detach();
        _context = null;
        _component = null;
        _reconciler.Reset();
    }
}
