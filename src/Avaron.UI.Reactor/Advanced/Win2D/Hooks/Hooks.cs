using System.Windows.Threading;
using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Advanced.Win2D;

public sealed class CanvasDevice
{
    public static CanvasDevice Shared { get; } = new();
    public static CanvasDevice GetSharedDevice() => Shared;
}

public static class UseDrawCommandHook
{
    public static Action<CanvasDrawingSession, CanvasDrawEventArgs> UseDrawCommand<TState>(this RenderContext ctx, TState state, Action<CanvasDrawingSession, CanvasDrawEventArgs, TState> draw, object[] deps)
    {
        ArgumentNullException.ThrowIfNull(ctx); ArgumentNullException.ThrowIfNull(draw); ArgumentNullException.ThrowIfNull(deps);
        return ctx.UseMemo(() => new Action<CanvasDrawingSession, CanvasDrawEventArgs>((session, args) => draw(session, args, state)), deps);
    }
}

public static class UseDrawStateHook
{
    public static Ref<T> UseDrawState<T>(this RenderContext ctx, Func<T> init) where T : class
    {
        ArgumentNullException.ThrowIfNull(ctx); ArgumentNullException.ThrowIfNull(init);
        var holder = ctx.UseRef<Ref<T>?>(null); if (holder.Current is null) holder.Current = new Ref<T>(init());
        return holder.Current;
    }
}

public static class UseCanvasResourcesHook
{
    public static Ref<TResources?> UseCanvasResources<TResources>(this RenderContext ctx, Func<CanvasDevice, ValueTask<TResources>> create, Action<TResources>? dispose = null) where TResources : class
    {
        ArgumentNullException.ThrowIfNull(ctx); ArgumentNullException.ThrowIfNull(create);
        var resources = ctx.UseRef<TResources?>(null); var createRef = ctx.UseRef(create); var disposeRef = ctx.UseRef(dispose);
        createRef.Current = create; disposeRef.Current = dispose;
        ctx.UseEffect(() =>
        {
            var lifecycle = new CanvasResourceLifecycle<TResources>(
                resources,
                createRef,
                disposeRef,
                Dispatcher.FromThread(Thread.CurrentThread));
            lifecycle.Start();
            return lifecycle.Dispose;
        }, create, dispose);
        return resources;
    }

    /// <summary>
    /// Owns one asynchronous resource creation attempt.  The hook deliberately
    /// does not use <c>Task.Run</c>: a Win2D resource factory may need the UI
    /// synchronization context, and its returned <see cref="ValueTask{T}"/>
    /// already controls whether work is synchronous or asynchronous.
    /// </summary>
    private sealed class CanvasResourceLifecycle<T>(
        Ref<T?> target,
        Ref<Func<CanvasDevice, ValueTask<T>>> factory,
        Ref<Action<T>?> disposer,
        Dispatcher? dispatcher)
        where T : class
    {
        private readonly object _gate = new();
        private readonly Ref<T?> _target = target;
        private readonly Ref<Func<CanvasDevice, ValueTask<T>>> _factory = factory;
        private readonly Ref<Action<T>?> _disposer = disposer;
        private readonly Dispatcher? _dispatcher = dispatcher;
        private T? _resource;
        private bool _disposed;

        public void Start() => _ = CreateAsync();

        private async Task CreateAsync()
        {
            T? value = null;
            try
            {
                value = await _factory.Current(CanvasDevice.GetSharedDevice());
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception error)
            {
                // Creation is fire-and-forget by design (the hook returns a Ref),
                // so observe failures here instead of creating an unobserved task.
                System.Diagnostics.Debug.WriteLine($"Win2D canvas resource creation failed: {error}");
                return;
            }

            if (value is null) return;
            Publish(value);
        }

        private void Publish(T value)
        {
            if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            {
                try
                {
                    dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() => PublishOnDispatcher(value)));
                    return;
                }
                catch (InvalidOperationException)
                {
                    // A dispatcher that is shutting down cannot accept work.  The
                    // resource is still owned by this lifecycle and is disposed below.
                }
            }
            PublishOnDispatcher(value);
        }

        private void PublishOnDispatcher(T value)
        {
            bool retain;
            lock (_gate)
            {
                retain = !_disposed;
                if (retain)
                {
                    _resource = value;
                    _target.Current = value;
                }
            }
            if (!retain) DisposeValue(value);
        }

        public void Dispose()
        {
            T? value;
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                value = _resource;
                _resource = null;
                _target.Current = null;
            }
            if (value is not null) DisposeValue(value);
        }

        private void DisposeValue(T value)
        {
            var custom = _disposer.Current;
            if (custom is not null) custom(value);
            else if (value is IDisposable disposable) disposable.Dispose();
        }
    }
}

public static class ComponentCanvasResourcesExtensions
{
    /// <summary>Component-friendly wrapper for <see cref="UseCanvasResourcesHook.UseCanvasResources"/>.</summary>
    public static Ref<TResources?> UseCanvasResources<TResources>(this Component component,
        Func<CanvasDevice, ValueTask<TResources>> create,
        Action<TResources>? dispose = null)
        where TResources : class =>
        component.HookContext.UseCanvasResources(create, dispose);
}
