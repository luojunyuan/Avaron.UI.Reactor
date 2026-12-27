using Avaron.UI.Reactor.Core.V1Protocol;

namespace Avaron.UI.Reactor.Advanced.Win2D;

/// <summary>
/// V1 handler for the WPF-backed manual Win2D canvas.
/// </summary>
public sealed class Win2DCanvasHandler : IElementHandler<Win2DCanvasElement, CanvasControl>
{
    public CanvasControl Mount(MountContext ctx, Win2DCanvasElement el)
    {
        var control = ctx.RentControl<CanvasControl>();
        Reconciler.SetElementTag(control, el);
        Apply(control, el);
        ctx.ApplySetters(el.Setters, control);
        if (el.OnCreateResources is not null)
            _ = control.EnsureResourcesAsync();
        return control;
    }

    public void Update(
        UpdateContext ctx,
        Win2DCanvasElement oldEl,
        Win2DCanvasElement newEl,
        CanvasControl ctrl)
    {
        Reconciler.SetElementTag(ctrl, newEl);
        Win2DSharedDeviceGuard.EnsureUseSharedDeviceUnchanged(
            oldEl.UseSharedDevice, newEl.UseSharedDevice);

        var clearChanged = ctrl.ClearColor != newEl.ClearColor;
        var redrawChanged = !Equals(oldEl.RedrawKey, newEl.RedrawKey);
        Apply(ctrl, newEl);
        ctx.ApplySetters(newEl.Setters, ctrl);

        if (clearChanged || redrawChanged)
            ctrl.Invalidate();
        if (oldEl.OnCreateResources is null && newEl.OnCreateResources is not null)
            _ = ctrl.EnsureResourcesAsync();
    }

    public void Unmount(UnmountContext ctx, CanvasControl ctrl)
    {
        ctrl.ClearElementHandlers();
        ctx.ReturnControl(ctrl);
    }

    private static void Apply(CanvasControl control, Win2DCanvasElement element)
    {
        control.UseSharedDevice = element.UseSharedDevice;
        control.ClearColor = element.ClearColor;
        control.RedrawKey = element.RedrawKey;
        control.SetElementDrawHandler(element.OnDraw is null
            ? null
            : args => element.OnDraw(args.DrawingSession, args));
        control.SetElementResourcesHandler(element.OnCreateResources is null
            ? null
            : () => element.OnCreateResources(control));
    }
}
