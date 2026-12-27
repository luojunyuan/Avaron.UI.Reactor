using System.Windows;
using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

public class DescriptorHandler<TElement, TControl>(ControlDescriptor<TElement, TControl> descriptor)
    : IElementHandler<TElement, TControl>, IDescriptorBackedHandler
    where TElement : Element where TControl : FrameworkElement, new()
{
    public ControlDescriptor<TElement, TControl> Descriptor { get; } = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
    public ChildrenStrategy<TElement, TControl>? Children => Descriptor.Children;
    public ChildrenStrategy<TElement, TControl>? ChildrenForUnmount => Children;

    public TControl Mount(MountContext ctx, TElement el)
    {
        var control = ctx.RentControl(Descriptor.PoolPolicy, Descriptor.Factory);
        ProtocolState.SetCurrent(control, el);
        foreach (var entry in Descriptor.Properties)
            entry.Mount(in ctx, control, el);
        Subscribe(ctx.BindFor(control, el), control, el);
        ApplySetters(el, control);
        return control;
    }

    public void Update(UpdateContext ctx, TElement oldEl, TElement newEl, TControl control)
    {
        ProtocolState.SetCurrent(control, newEl);
        Subscribe(ctx.BindFor(control, newEl), control, newEl);
        foreach (var entry in Descriptor.Properties)
            entry.Update(in ctx, control, oldEl, newEl);
        ApplySetters(newEl, control);
    }

    public void AfterChildrenMount(MountContext ctx, TElement element, TControl control) =>
        Descriptor.AfterChildrenMount?.Invoke(in ctx, element, control);

    public void Unmount(UnmountContext ctx, TControl control)
    {
        foreach (var entry in Descriptor.Properties)
            entry.Unmount(in ctx, control);
        Descriptor.OnUnmount?.Invoke(in ctx, control);
        if (Descriptor.PoolPolicy is { } policy)
            ctx.ReturnControl(control, policy);
    }

    private void Subscribe(ReactorBinding<TElement> binding, TControl control, TElement element)
    {
        foreach (var entry in Descriptor.Properties)
            entry.EnsureSubscribed(binding, control, element);
    }

    private void ApplySetters(TElement element, TControl control)
    {
        if (Descriptor.GetSetters?.Invoke(element) is { Length: > 0 } setters)
        {
            ReactorBinding.WriteSuppressed(control, target => Reconciler.ApplySetters(setters, target));
            foreach (var entry in Descriptor.Properties)
            {
                if (entry.ObservesSetters)
                    entry.AfterSetters(control, element);
            }
        }
    }
}

internal interface IDescriptorBackedHandler;
