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
            _ = Task.Run(async () =>
            {
                var value = await createRef.Current(CanvasDevice.GetSharedDevice()); resources.Current = value;
            });
            return () => { if (resources.Current is { } value) { disposeRef.Current?.Invoke(value); if (disposeRef.Current is null && value is IDisposable disposable) disposable.Dispose(); resources.Current = null; } };
        }, create, dispose);
        return resources;
    }
}