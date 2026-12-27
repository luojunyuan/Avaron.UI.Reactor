using System.Runtime.CompilerServices;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

public sealed class ElementSlotOptions<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    public Func<TElement, Element?>? GetChild { get; init; }
    public Func<TElement, IconData?>? GetIcon { get; init; }
    public Func<TElement, string?>? GetText { get; init; }
    public Func<DependencyProperty>? GetProperty { get; init; }
    public Func<TControl, object?>? Read { get; init; }
    public Action<TControl, object?>? Write { get; init; }
}

internal sealed class ElementSlotPropEntry<TElement, TControl>(
    ElementSlotOptions<TElement, TControl> options, bool reactorCreatesControl) : PropEntry<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    private readonly ConditionalWeakTable<TControl, Slot> _slots = new();

    public override void Mount(TControl ctrl, TElement el) =>
        throw new InvalidOperationException("Element slots require a mount context.");

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl) =>
        throw new InvalidOperationException("Element slots require an update context.");

    public override void Mount(in MountContext ctx, TControl ctrl, TElement el)
    {
        var element = Child(el);
        Write(ctrl, ctx.ReconcileChild(null, element, child => Write(ctrl, child, el)), el);
    }

    public override void Update(in UpdateContext ctx, TControl ctrl, TElement oldEl, TElement newEl)
    {
        var slot = _slots.GetOrCreateValue(ctrl);
        Write(ctrl, ctx.ReconcileChild(slot.Presented, Child(newEl), child => Write(ctrl, child, newEl)), newEl);
    }

    internal override void Unmount(in UnmountContext ctx, TControl ctrl)
    {
        if (_slots.Remove(ctrl))
            SetValue(ctrl, null);
    }

    private Element? Child(TElement element) =>
        options.GetChild?.Invoke(element) ??
        (options.GetIcon?.Invoke(element) is { } icon ? new IconElement(icon) : null);

    private void Write(TControl control, UIElement? child, TElement element)
    {
        var slot = _slots.GetOrCreateValue(control);
        slot.Presented = child;
        object? value = child ?? (object?)options.GetText?.Invoke(element);
        var current = options.Read is { } read ? read(control) :
            options.GetProperty is { } property ? control.GetValue(property()) : slot.Value;

        if (!Equals(value, current))
            SetValue(control, value);
        slot.Value = value;
    }

    private void SetValue(TControl control, object? value)
    {
        if (options.Write is { } write)
            write(control, value);
        else if (options.GetProperty is { } property)
        {
            if (value is null && reactorCreatesControl)
                control.ClearValue(property());
            else
                control.SetCurrentValue(property(), value);
        }
        else
            throw new InvalidOperationException("An element slot requires Write or GetProperty.");
    }

    private sealed class Slot
    {
        internal UIElement? Presented;
        internal object? Value;
    }
}
