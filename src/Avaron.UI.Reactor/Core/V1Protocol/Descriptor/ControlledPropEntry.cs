using System.ComponentModel;

using System.Windows;
using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

internal sealed class ControlledPropEntry<TElement, TControl, TValue, TArgs>(
    Func<TElement, Optional<TValue>> get,
    Action<TControl, TValue> set,
    Action<FrameworkElement, EventHandler<TArgs>> subscribe,
    Action<FrameworkElement, EventHandler<TArgs>> unsubscribe,
    Func<TElement, Action<TValue>?> callback,
    Func<TControl, TValue> readBack,
    IEqualityComparer<TValue>? comparer) : PropEntry<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    private readonly IEqualityComparer<TValue> _comparer = comparer ?? EqualityComparer<TValue>.Default;

    public override void Mount(TControl ctrl, TElement el) => Write(ctrl, el);
    public override void Update(TControl ctrl, TElement oldEl, TElement newEl) => Write(ctrl, newEl);

    private void Write(TControl control, TElement element)
    {
        var desired = get(element);
        if (desired.HasValue && !_comparer.Equals(desired.Value, readBack(control)))
            ReactorBinding.WriteSuppressed(control, target => set(target, desired.Value));
    }

    public override void EnsureSubscribed(ReactorBinding<TElement> binding, TControl ctrl, TElement el)
    {
        var state = ProtocolState.Get(ctrl);
        if (callback(el) is null || state.Unsubscribe.ContainsKey(this))
            return;

        EventHandler<TArgs> handler = (_, _) =>
        {
            if (state.Current is TElement current && !ReactorBinding.ShouldSuppressEcho(ctrl))
                callback(current)?.Invoke(readBack(ctrl));
        };

        subscribe(ctrl, handler);
        state.Unsubscribe.Add(this, () => unsubscribe(ctrl, handler));
    }
}

public delegate void DependencyPropertyChangedCallback(DependencyObject sender, DependencyProperty dp);

internal sealed class ImmediatePropEntry<TElement, TControl, TPayload>(
    Func<TElement, Delegate?> callbackGate,
    DependencyProperty observeProperty,
    DependencyPropertyChangedCallback observeCallback,
    Func<TPayload, bool> observeSlotIsNull,
    Action<TPayload, DependencyPropertyChangedCallback> setObserveSlot,
    RoutedEventHandler? loadedHook) : PropEntry<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement where TPayload : class, new()
{
    public override void Mount(TControl ctrl, TElement el) { }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl) { }

    public override void EnsureSubscribed(ReactorBinding<TElement> binding, TControl ctrl, TElement el)
    {
        var state = ProtocolState.Get(ctrl);
        if (callbackGate(el) is null || state.Unsubscribe.ContainsKey(this))
            return;

        var payload = ProtocolState.GetPayload<TPayload>(ctrl);
        if (observeSlotIsNull(payload))
            setObserveSlot(payload, observeCallback);

        var descriptor = DependencyPropertyDescriptor.FromProperty(observeProperty, ctrl.GetType())
            ?? throw new InvalidOperationException($"Cannot observe {observeProperty.Name} on {ctrl.GetType().Name}.");
        EventHandler changed = (_, _) =>
        {
            if (state.Current is TElement current && callbackGate(current) is not null &&
                !ReactorBinding.ShouldSuppressEcho(ctrl))
                observeCallback(ctrl, observeProperty);
        };
        descriptor.AddValueChanged(ctrl, changed);
        if (loadedHook is not null)
            ctrl.Loaded += loadedHook;
        state.Unsubscribe.Add(this, () =>
        {
            descriptor.RemoveValueChanged(ctrl, changed);
            if (loadedHook is not null)
                ctrl.Loaded -= loadedHook;
        });
    }
}
