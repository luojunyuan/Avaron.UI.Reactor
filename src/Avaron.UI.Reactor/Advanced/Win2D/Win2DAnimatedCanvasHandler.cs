using Avaron.UI.Reactor.Core.V1Protocol;

namespace Avaron.UI.Reactor.Advanced.Win2D;

/// <summary>
/// V1 handler for the WPF-backed animated Win2D canvas.
/// </summary>
public sealed class Win2DAnimatedCanvasHandler : IElementHandler<Win2DAnimatedCanvasElement, CanvasAnimatedControl>
{
    public CanvasAnimatedControl Mount(MountContext ctx, Win2DAnimatedCanvasElement el)
    {
        var control = ctx.RentControl<CanvasAnimatedControl>();
        Reconciler.SetElementTag(control, el);
        Apply(control, el);
        ctx.ApplySetters(el.Setters, control);
        if (el.OnCreateResources is not null)
            _ = control.EnsureResourcesAsync();
        return control;
    }

    public void Update(
        UpdateContext ctx,
        Win2DAnimatedCanvasElement oldEl,
        Win2DAnimatedCanvasElement newEl,
        CanvasAnimatedControl ctrl)
    {
        Reconciler.SetElementTag(ctrl, newEl);
        Win2DSharedDeviceGuard.EnsureUseSharedDeviceUnchanged(
            oldEl.UseSharedDevice, newEl.UseSharedDevice);

        var clearChanged = ctrl.ClearColor != newEl.ClearColor;
        var callbackWasMissing = oldEl.OnCreateResources is null;
        Apply(ctrl, newEl);
        ctx.ApplySetters(newEl.Setters, ctrl);

        if (clearChanged)
            ctrl.Invalidate();
        if (callbackWasMissing && newEl.OnCreateResources is not null)
            _ = ctrl.EnsureResourcesAsync();
    }

    public void Unmount(UnmountContext ctx, CanvasAnimatedControl ctrl)
    {
        ctrl.ClearElementHandlers();
        ctx.ReturnControl(ctrl);
    }

    private static void Apply(CanvasAnimatedControl control, Win2DAnimatedCanvasElement element)
    {
        control.UseSharedDevice = element.UseSharedDevice;
        control.ClearColor = element.ClearColor;
        control.TargetElapsedTime = element.TargetElapsedTime;
        control.Paused = element.IsPaused;
        control.DrawState = element.DrawState;
        control.SetElementAnimatedHandlers(
            element.IsPaused || element.OnUpdate is null
                ? null
                : args => element.OnUpdate(args, element.DrawState),
            element.OnDraw is null
                ? null
                : args => element.OnDraw(args.DrawingSession, args, element.DrawState));
        control.SetElementResourcesHandler(element.OnCreateResources is null
            ? null
            : () => element.OnCreateResources(control));
    }
}
