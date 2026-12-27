using Avaron.UI.Reactor.Core.V1Protocol;

namespace Avaron.UI.Reactor.Advanced.Win2D;

/// <summary>
/// V1 handler for the WPF-backed virtual Win2D canvas.
/// </summary>
public sealed class Win2DVirtualCanvasHandler : IElementHandler<Win2DVirtualCanvasElement, CanvasVirtualControl>
{
    public CanvasVirtualControl Mount(MountContext ctx, Win2DVirtualCanvasElement el)
    {
        var control = ctx.RentControl<CanvasVirtualControl>();
        Reconciler.SetElementTag(control, el);
        Apply(control, el);
        ctx.ApplySetters(el.Setters, control);
        if (el.OnCreateResources is not null)
            _ = control.EnsureResourcesAsync();
        InvalidateRegions(control, el.InvalidateRegions);
        return control;
    }

    public void Update(
        UpdateContext ctx,
        Win2DVirtualCanvasElement oldEl,
        Win2DVirtualCanvasElement newEl,
        CanvasVirtualControl ctrl)
    {
        Reconciler.SetElementTag(ctrl, newEl);
        Win2DSharedDeviceGuard.EnsureUseSharedDeviceUnchanged(
            oldEl.UseSharedDevice, newEl.UseSharedDevice);

        Apply(ctrl, newEl);
        ctx.ApplySetters(newEl.Setters, ctrl);
        if (oldEl.OnCreateResources is null && newEl.OnCreateResources is not null)
            _ = ctrl.EnsureResourcesAsync();
        if (!ReferenceEquals(oldEl.InvalidateRegions, newEl.InvalidateRegions))
            InvalidateRegions(ctrl, newEl.InvalidateRegions);
    }

    public void Unmount(UnmountContext ctx, CanvasVirtualControl ctrl)
    {
        ctrl.ClearElementHandlers();
        ctx.ReturnControl(ctrl);
    }

    private static void Apply(CanvasVirtualControl control, Win2DVirtualCanvasElement element)
    {
        control.UseSharedDevice = element.UseSharedDevice;
        control.ContentSize = element.ContentSize;
        control.RegionDraw = element.OnRegionDraw;
        control.SetElementRegionInvalidatedHandler(
            element.OnRegionDraw is null
                ? null
                : control.QueueInvalidatedRegions);
        control.SetElementResourcesHandler(element.OnCreateResources is null
            ? null
            : () => element.OnCreateResources(control));
    }

    private static void InvalidateRegions(CanvasVirtualControl control, IReadOnlyList<System.Windows.Rect>? regions)
    {
        if (regions is null) return;
        foreach (var region in regions)
            control.Invalidate(region);
    }
}
