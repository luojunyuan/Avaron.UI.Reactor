using System.Diagnostics.CodeAnalysis;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

public delegate void AfterChildrenMountCallback<TElement, TControl>(
    in MountContext ctx, TElement element, TControl control)
    where TElement : Element
    where TControl : FrameworkElement;

public delegate void DescriptorUnmountCallback<TControl>(in UnmountContext ctx, TControl control)
    where TControl : FrameworkElement;

public sealed class ControlDescriptor<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement, new()
{
    private readonly List<PropEntry<TElement, TControl>> _properties = new();
    private int _referenceSlotCount;

    public Func<TControl>? Factory { get; init; }

    public PoolPolicy<TControl>? PoolPolicy { get; init; }

    public ChildrenStrategy<TElement, TControl>? Children { get; set; }

    public AfterChildrenMountCallback<TElement, TControl>? AfterChildrenMount
    {
        get => _afterChildrenMount;
        init => _afterChildrenMount = value;
    }

    private AfterChildrenMountCallback<TElement, TControl>? _afterChildrenMount;

    public ControlDescriptor<TElement, TControl> WithAfterChildrenMount(
        AfterChildrenMountCallback<TElement, TControl> callback)
    {
        _afterChildrenMount = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    public DescriptorUnmountCallback<TControl>? OnUnmount
    {
        get => _onUnmount;
        init => _onUnmount = value;
    }

    private DescriptorUnmountCallback<TControl>? _onUnmount;

    public ControlDescriptor<TElement, TControl> WithUnmount(
        DescriptorUnmountCallback<TControl> callback)
    {
        _onUnmount = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    public Func<TElement, Action<TControl>[]>? GetSetters { get; init; }

    public IReadOnlyList<PropEntry<TElement, TControl>> Properties => _properties;


    public ControlDescriptor<TElement, TControl> OneWay<TValue>(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set,
        IEqualityComparer<TValue>? comparer = null)
    {
        _properties.Add(new OneWayPropEntry<TElement, TControl, TValue>(get, set, comparer));
        return this;
    }

    public ControlDescriptor<TElement, TControl> OneWay<TValue>(
        Func<TElement, Optional<TValue>> get,
        Action<TControl, TValue> set,
        DependencyProperty dp,
        IEqualityComparer<TValue>? comparer = null)
    {
        _properties.Add(new OneWayClearValuePropEntry<TElement, TControl, TValue>(get, set, dp, comparer));
        return this;
    }

    public ControlDescriptor<TElement, TControl> OneWayConditional<TValue>(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set,
        Func<TElement, bool> shouldWrite,
        IEqualityComparer<TValue>? comparer = null)
    {
        _properties.Add(new OneWayConditionalPropEntry<TElement, TControl, TValue>(get, set, shouldWrite, comparer));
        return this;
    }

    public ControlDescriptor<TElement, TControl> Initial<TValue>(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set)
    {
        _properties.Add(new InitialPropEntry<TElement, TControl, TValue>(get, set));
        return this;
    }

    public ControlDescriptor<TElement, TControl> InitialOnly<TValue>(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set)
    {
        _properties.Add(new InitialOnlyPropEntry<TElement, TControl, TValue>(get, set));
        return this;
    }

    public ControlDescriptor<TElement, TControl> Reference<TTarget>(
        Func<TElement, ElementRef<TTarget>?> get,
        Action<TControl, TTarget?> set)
        where TTarget : FrameworkElement
    {
        _properties.Add(new ReferencePropEntry<TElement, TControl, TTarget>(get, set, 300_000 + _referenceSlotCount++));
        return this;
    }

    public ControlDescriptor<TElement, TControl> Reference(
        Func<TElement, ElementRef?> get,
        Action<TControl, FrameworkElement?> set)
    {
        _properties.Add(new UntypedReferencePropEntry<TElement, TControl>(get, set, 300_000 + _referenceSlotCount++));
        return this;
    }

    public ControlDescriptor<TElement, TControl> ReferenceList<TTarget>(
        Func<TElement, IReadOnlyList<ElementRef<TTarget>>?> get,
        Action<TControl, IReadOnlyList<TTarget>> apply)
        where TTarget : FrameworkElement
    {
        _properties.Add(new ReferenceListPropEntry<TElement, TControl, TTarget>(get, apply, 300_000 + _referenceSlotCount++));
        return this;
    }

    public ControlDescriptor<TElement, TControl> Controlled<TValue, TArgs>(
        Func<TElement, Optional<TValue>> get,
        Action<TControl, TValue> set,
        Action<FrameworkElement, EventHandler<TArgs>> subscribe,
        Action<FrameworkElement, EventHandler<TArgs>> unsubscribe,
        Func<TElement, Action<TValue>?> callback,
        Func<TControl, TValue> readBack,
        IEqualityComparer<TValue>? comparer = null)
    {
        _properties.Add(new ControlledPropEntry<TElement, TControl, TValue, TArgs>(
            get, set, subscribe, unsubscribe, callback, readBack, comparer));
        return this;
    }

    public ControlDescriptor<TElement, TControl> HandCodedControlled<TPayload, TValue, TDelegate>(
        Func<TElement, Optional<TValue>> get,
        Action<TControl, TValue> set,
        Func<TControl, TValue> readBack,
        Action<TControl, TDelegate> subscribe,
        Func<TElement, Action<TValue>?> callback,
        TDelegate trampoline,
        Func<TPayload, bool> slotIsNull,
        Action<TPayload, TDelegate> setSlot,
        IEqualityComparer<TValue>? comparer = null,
        bool valueDiffEcho = false,
        bool armOnMount = false)
        where TPayload : class, new()
        where TDelegate : Delegate
    {
        _properties.Add(new HandCodedControlledPropEntry<TElement, TControl, TPayload, TValue, TDelegate>(
            get, set, readBack, subscribe, callback, trampoline, slotIsNull, setSlot, comparer, valueDiffEcho, armOnMount));
        return this;
    }

    public ControlDescriptor<TElement, TControl> HandCodedEvent<TPayload, TDelegate>(
        Action<TControl, TDelegate> subscribe,
        Func<TElement, Delegate?> callbackPresent,
        TDelegate trampoline,
        Func<TPayload, bool> slotIsNull,
        Action<TPayload, TDelegate> setSlot)
        where TPayload : class, new()
        where TDelegate : Delegate
    {
        _properties.Add(new HandCodedEventPropEntry<TElement, TControl, TPayload, TDelegate>(
            subscribe, callbackPresent, trampoline, slotIsNull, setSlot));
        return this;
    }

    public ControlDescriptor<TElement, TControl> CoercingOneWay<TValue>(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set,
        Func<TControl, TValue, bool> coercesController,
        IEqualityComparer<TValue>? comparer = null)
    {
        _properties.Add(new CoercingOneWayPropEntry<TElement, TControl, TValue>(get, set, coercesController, comparer));
        return this;
    }

    public ControlDescriptor<TElement, TControl> Imperative(
        Action<TControl, TElement> mount,
        Action<TControl, TElement, TElement> update)
    {
        _properties.Add(new ImperativePropEntry<TElement, TControl>(mount, update));
        return this;
    }

    public ControlDescriptor<TElement, TControl> ImperativeBridged(
        Action<MountContext, TControl, TElement> mount,
        Action<UpdateContext, TControl, TElement, TElement> update)
    {
        _properties.Add(new ImperativeBridgedPropEntry<TElement, TControl>(mount, update));
        return this;
    }

    public ControlDescriptor<TElement, TControl> ImperativeBridged(
        Action<MountContext, TControl, TElement> mount,
        Action<UpdateContext, TControl, TElement, TElement> update,
        Action<UnmountContext, TControl> unmount)
    {
        _properties.Add(new ImperativeBridgedPropEntry<TElement, TControl>(mount, update, unmount));
        return this;
    }

    public ControlDescriptor<TElement, TControl> ElementSlot(ElementSlotOptions<TElement, TControl> options)
    {
        _properties.Add(new ElementSlotPropEntry<TElement, TControl>(
            options, reactorCreatesControl: Factory is null && PoolPolicy is null));
        return this;
    }

    public ControlDescriptor<TElement, TControl> OneWayBridged<TValue>(
        Func<TElement, TValue> get,
        OneWayBridgedSetter<TControl, TValue> set,
        Func<TElement, bool> shouldWrite,
        IEqualityComparer<TValue>? comparer = null)
    {
        _properties.Add(new OneWayBridgedPropEntry<TElement, TControl, TValue>(get, set, shouldWrite, comparer));
        return this;
    }

    public ControlDescriptor<TElement, TControl> Immediate<TPayload>(
        Func<TElement, Delegate?> callbackGate,
        System.Windows.DependencyProperty observeProperty,
        DependencyPropertyChangedCallback observeCallback,
        Func<TPayload, bool> observeSlotIsNull,
        Action<TPayload, DependencyPropertyChangedCallback> setObserveSlot,
        System.Windows.RoutedEventHandler? loadedHook)
        where TPayload : class, new()
    {
        _properties.Add(new ImmediatePropEntry<TElement, TControl, TPayload>(
            callbackGate, observeProperty, observeCallback,
            observeSlotIsNull, setObserveSlot, loadedHook));
        return this;
    }

    public ControlDescriptor<TElement, TControl> CollectionDiffControlled<TPayload, TItem, TKey, TDelegate>(
        Func<TElement, IReadOnlyList<TItem>> get,
        Func<TControl, IList<TItem>> getVector,
        Func<TItem, TKey> key,
        Action<TControl, TDelegate> subscribe,
        Func<TElement, Delegate?> callbackPresent,
        TDelegate trampoline,
        Func<TPayload, bool> slotIsNull,
        Action<TPayload, TDelegate> setSlot,
        IEqualityComparer<TKey>? keyComparer = null)
        where TPayload : class, new()
        where TKey : notnull
        where TDelegate : Delegate
    {
        _properties.Add(new CollectionDiffControlledPropEntry<TElement, TControl, TPayload, TItem, TKey, TDelegate>(
            get, getVector, key, subscribe, callbackPresent, trampoline, slotIsNull, setSlot, keyComparer));
        return this;
    }

    public TControl Mount(TElement element)
    {
        var control = Factory?.Invoke() ?? new TControl();
        Mount(control, element);
        return control;
    }

    public void Mount(TControl control, TElement element)
    {
        var binding = new ReactorBinding<TElement>(control, element);
        foreach (var entry in Properties)
        {
            entry.Mount(control, element);
            entry.EnsureSubscribed(binding, control, element);
        }
    }

    public void Update(TControl control, TElement previous, TElement next)
    {
        var binding = new ReactorBinding<TElement>(control, next);
        foreach (var entry in Properties)
        {
            entry.EnsureSubscribed(binding, control, next);
            entry.Update(control, previous, next);
        }
    }

    public void Unmount(TControl control)
    {
        ProtocolState.Detach(control);
        ReferenceEdgeWiring.TeardownReferenceEdges(control);
    }
}
