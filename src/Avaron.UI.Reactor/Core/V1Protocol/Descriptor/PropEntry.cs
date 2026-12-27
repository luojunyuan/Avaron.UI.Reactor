using System.Diagnostics.CodeAnalysis;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

public abstract class PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    public abstract void Mount(TControl ctrl, TElement el);

    public abstract void Update(TControl ctrl, TElement oldEl, TElement newEl);

    public virtual void Mount(in MountContext ctx, TControl ctrl, TElement el)
        => Mount(ctrl, el);

    public virtual void Update(in UpdateContext ctx, TControl ctrl, TElement oldEl, TElement newEl)
        => Update(ctrl, oldEl, newEl);

    internal virtual bool HasUnmount => false;
    internal virtual void Unmount(in UnmountContext ctx, TControl ctrl) { }

    internal virtual bool ForcesTagAtMount => HasUnmount;

    internal virtual bool ObservesSetters => false;
    internal virtual void AfterSetters(TControl ctrl, TElement el) { }

    internal virtual bool OwnsChild => false;
    internal virtual bool HidesChild(TControl ctrl, TElement el) => false;
    internal virtual void VisitChild(TControl ctrl, Action<UIElement> visit) { }

    public virtual void EnsureSubscribed(
        ReactorBinding<TElement> binding,
        TControl ctrl,
        TElement el) { }
}


internal sealed class OneWayPropEntry<TElement, TControl, TValue> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, TValue> _get;
    private readonly Action<TControl, TValue> _set;
    private readonly IEqualityComparer<TValue> _comparer;

    public OneWayPropEntry(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set,
        IEqualityComparer<TValue>? comparer = null)
    {
        _get = get;
        _set = set;
        _comparer = comparer ?? EqualityComparer<TValue>.Default;
    }

    public override void Mount(TControl ctrl, TElement el) => _set(ctrl, _get(el));

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
        var nv = _get(newEl);
        if (!_comparer.Equals(_get(oldEl), nv))
            _set(ctrl, nv);
    }
}

internal sealed class OneWayClearValuePropEntry<TElement, TControl, TValue> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, Optional<TValue>> _get;
    private readonly Action<TControl, TValue> _set;
    private readonly DependencyProperty _dp;
    private readonly IEqualityComparer<TValue> _comparer;

    public OneWayClearValuePropEntry(
        Func<TElement, Optional<TValue>> get,
        Action<TControl, TValue> set,
        DependencyProperty dp,
        IEqualityComparer<TValue>? comparer = null)
    {
        _get = get;
        _set = set;
        _dp = dp;
        _comparer = comparer ?? EqualityComparer<TValue>.Default;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        var vOpt = _get(el);
        if (vOpt.HasValue)
            _set(ctrl, vOpt.Value);
        else if (!ReferenceEquals(ctrl.ReadLocalValue(_dp), DependencyProperty.UnsetValue))
        {
            ctrl.ClearValue(_dp);
        }
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
        var ovOpt = _get(oldEl);
        var nvOpt = _get(newEl);
        if (!nvOpt.HasValue)
        {
            if (ovOpt.HasValue)
                ctrl.ClearValue(_dp);
            return;
        }

        if (!ovOpt.HasValue || !_comparer.Equals(ovOpt.Value, nvOpt.Value))
            _set(ctrl, nvOpt.Value);
    }
}

internal sealed class OneWayConditionalPropEntry<TElement, TControl, TValue> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, TValue> _get;
    private readonly Action<TControl, TValue> _set;
    private readonly Func<TElement, bool> _shouldWrite;
    private readonly IEqualityComparer<TValue> _comparer;

    public OneWayConditionalPropEntry(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set,
        Func<TElement, bool> shouldWrite,
        IEqualityComparer<TValue>? comparer = null)
    {
        _get = get;
        _set = set;
        _shouldWrite = shouldWrite;
        _comparer = comparer ?? EqualityComparer<TValue>.Default;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        if (_shouldWrite(el)) _set(ctrl, _get(el));
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
        if (!_shouldWrite(newEl)) return;
        var nv = _get(newEl);
        if (!_shouldWrite(oldEl) || !_comparer.Equals(_get(oldEl), nv))
            _set(ctrl, nv);
    }
}

internal sealed class InitialPropEntry<TElement, TControl, TValue> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, TValue> _get;
    private readonly Action<TControl, TValue> _set;

    public InitialPropEntry(Func<TElement, TValue> get, Action<TControl, TValue> set)
    {
        _get = get;
        _set = set;
    }

    public override void Mount(TControl ctrl, TElement el) => _set(ctrl, _get(el));
    public override void Update(TControl ctrl, TElement oldEl, TElement newEl) { /* never */ }
}

internal sealed class InitialOnlyPropEntry<TElement, TControl, TValue> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, TValue> _get;
    private readonly Action<TControl, TValue> _set;

    public InitialOnlyPropEntry(Func<TElement, TValue> get, Action<TControl, TValue> set)
    {
        _get = get;
        _set = set;
    }

    public override void Mount(TControl ctrl, TElement el) => _set(ctrl, _get(el));
    public override void Update(TControl ctrl, TElement oldEl, TElement newEl) { /* never */ }
}

internal sealed class ReferencePropEntry<TElement, TControl, TTarget> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
    where TTarget : FrameworkElement
{
    private readonly Func<TElement, ElementRef<TTarget>?> _get;
    private readonly Action<TControl, TTarget?> _set;
    private readonly int _slot;

    public ReferencePropEntry(
        Func<TElement, ElementRef<TTarget>?> get,
        Action<TControl, TTarget?> set,
        int slot)
    {
        _get = get;
        _set = set;
        _slot = slot;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        var cell = _get(el)?.Inner;
        _set(ctrl, cell?.Current as TTarget);
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
    }

    public override void EnsureSubscribed(
        ReactorBinding<TElement> binding,
        TControl ctrl,
        TElement el)
    {
        var cell = _get(el)?.Inner;
        ReferenceEdgeWiring.WireReferenceEdge(
            ctrl,
            _slot,
            cell,
            (c, target) => _set((TControl)c, target as TTarget));
    }
}

internal sealed class UntypedReferencePropEntry<TElement, TControl> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, ElementRef?> _get;
    private readonly Action<TControl, FrameworkElement?> _set;
    private readonly int _slot;

    public UntypedReferencePropEntry(
        Func<TElement, ElementRef?> get,
        Action<TControl, FrameworkElement?> set,
        int slot)
    {
        _get = get;
        _set = set;
        _slot = slot;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        var cell = _get(el);
        _set(ctrl, cell?.Current);
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
    }

    public override void EnsureSubscribed(
        ReactorBinding<TElement> binding,
        TControl ctrl,
        TElement el)
    {
        ReferenceEdgeWiring.WireReferenceEdge(
            ctrl,
            _slot,
            _get(el),
            (c, target) => _set((TControl)c, target));
    }
}

internal sealed class ReferenceListPropEntry<TElement, TControl, TTarget> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
    where TTarget : FrameworkElement
{
    private readonly Func<TElement, IReadOnlyList<ElementRef<TTarget>>?> _get;
    private readonly Action<TControl, IReadOnlyList<TTarget>> _apply;
    private readonly int _slot;

    public ReferenceListPropEntry(
        Func<TElement, IReadOnlyList<ElementRef<TTarget>>?> get,
        Action<TControl, IReadOnlyList<TTarget>> apply,
        int slot)
    {
        _get = get;
        _apply = apply;
        _slot = slot;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        ApplyResolved(ctrl, el);
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
    }

    public override void EnsureSubscribed(
        ReactorBinding<TElement> binding,
        TControl ctrl,
        TElement el)
    {
        var refs = _get(el);
        List<ElementRef>? cells = null;
        if (refs is not null)
        {
            cells = new(refs.Count);
            foreach (var r in refs)
                if (r is not null)
                    cells.Add(r.Inner);
        }

        ReferenceEdgeWiring.WireReferenceListEdge(
            ctrl,
            _slot,
            cells,
            c => ApplyResolved((TControl)c, el),
            clearTarget: c => _apply((TControl)c, Array.Empty<TTarget>()));
    }

    private void ApplyResolved(TControl ctrl, TElement el)
    {
        var refs = _get(el);
        if (refs is null || refs.Count == 0)
        {
            _apply(ctrl, Array.Empty<TTarget>());
            return;
        }

        var resolved = new List<TTarget>(refs.Count);
        foreach (var r in refs)
        {
            if (r?.Inner.Current is TTarget target)
                resolved.Add(target);
        }
        _apply(ctrl, resolved);
    }
}

internal sealed class HandCodedControlledPropEntry<TElement, TControl, TPayload, TValue, TDelegate> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
    where TPayload : class, new()
    where TDelegate : Delegate
{
    private readonly Func<TElement, Optional<TValue>> _get;
    private readonly Action<TControl, TValue> _set;
    private readonly Func<TControl, TValue> _readBack;
    private readonly Action<TControl, TDelegate> _subscribe;
    private readonly Func<TElement, Action<TValue>?> _getCallback;
    private readonly TDelegate _trampoline;
    private readonly Func<TPayload, bool> _slotIsNull;
    private readonly Action<TPayload, TDelegate> _setSlot;
    private readonly IEqualityComparer<TValue> _comparer;
    private readonly bool _valueDiffEcho;
    private readonly bool _armOnMount;

    public HandCodedControlledPropEntry(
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
    {
        if (armOnMount && !valueDiffEcho)
            throw new ArgumentException(
                "armOnMount arms the value-diff echo, so it requires valueDiffEcho.", nameof(armOnMount));
        _get = get;
        _set = set;
        _readBack = readBack;
        _subscribe = subscribe;
        _getCallback = callback;
        _trampoline = trampoline;
        _slotIsNull = slotIsNull;
        _setSlot = setSlot;
        _comparer = comparer ?? EqualityComparer<TValue>.Default;
        _valueDiffEcho = valueDiffEcho;
        _armOnMount = armOnMount;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        if (_valueDiffEcho)
            ChangeEchoSuppressor.ClearExpectedEcho(ctrl);

        var vOpt = _get(el);
        if (!vOpt.HasValue) return;
        var v = vOpt.Value;
        if (_comparer.Equals(_readBack(ctrl), v))
            return;

        if (_armOnMount)
            WriteArmed(ctrl, el, v);
        else
            _set(ctrl, v);
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
        var nvOpt = _get(newEl);
        if (!nvOpt.HasValue) return;
        var nv = nvOpt.Value;
        var current = _readBack(ctrl);
        if (_comparer.Equals(current, nv))
            return;

        if (_valueDiffEcho)
            WriteArmed(ctrl, newEl, nv);
        else
            ReactorBinding.WriteSuppressed(ctrl, () => _set(ctrl, nv));
    }

    private void WriteArmed(TControl ctrl, TElement el, TValue v)
    {
        if (_getCallback(el) is not null)
        {
            var expected = v;
            var cmp = _comparer;
            ChangeEchoSuppressor.ArmExpectedEcho(
                ctrl, rb => cmp.Equals(rb is TValue tv ? tv : default!, expected));
        }
        _set(ctrl, v);
        if (!_comparer.Equals(_readBack(ctrl), v))
            ChangeEchoSuppressor.ClearExpectedEcho(ctrl);
    }

    public override void EnsureSubscribed(
        ReactorBinding<TElement> binding,
        TControl ctrl,
        TElement el)
    {
        if (_getCallback(el) is null) return;
        var payload = ProtocolState.GetPayload<TPayload>(ctrl);
        if (!_slotIsNull(payload)) return;
        _setSlot(payload, _trampoline);
        _subscribe(ctrl, _trampoline);
    }
}

internal sealed class HandCodedEventPropEntry<TElement, TControl, TPayload, TDelegate> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
    where TPayload : class, new()
    where TDelegate : Delegate
{
    private readonly Action<TControl, TDelegate> _subscribe;
    private readonly Func<TElement, Delegate?> _callbackPresent;
    private readonly TDelegate _trampoline;
    private readonly Func<TPayload, bool> _slotIsNull;
    private readonly Action<TPayload, TDelegate> _setSlot;

    public HandCodedEventPropEntry(
        Action<TControl, TDelegate> subscribe,
        Func<TElement, Delegate?> callbackPresent,
        TDelegate trampoline,
        Func<TPayload, bool> slotIsNull,
        Action<TPayload, TDelegate> setSlot)
    {
        _subscribe = subscribe;
        _callbackPresent = callbackPresent;
        _trampoline = trampoline;
        _slotIsNull = slotIsNull;
        _setSlot = setSlot;
    }

    public override void Mount(TControl ctrl, TElement el) { /* no DP write */ }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl) { /* no DP write */ }

    public override void EnsureSubscribed(
        ReactorBinding<TElement> binding,
        TControl ctrl,
        TElement el)
    {
        if (_callbackPresent(el) is null) return;
        var payload = ProtocolState.GetPayload<TPayload>(ctrl);
        if (!_slotIsNull(payload)) return;
        _setSlot(payload, _trampoline);
        _subscribe(ctrl, _trampoline);
    }
}

internal sealed class CoercingOneWayPropEntry<TElement, TControl, TValue> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, TValue> _get;
    private readonly Action<TControl, TValue> _set;
    private readonly Func<TControl, TValue, bool> _coercesController;
    private readonly IEqualityComparer<TValue> _comparer;

    public CoercingOneWayPropEntry(
        Func<TElement, TValue> get,
        Action<TControl, TValue> set,
        Func<TControl, TValue, bool> coercesController,
        IEqualityComparer<TValue>? comparer = null)
    {
        _get = get;
        _set = set;
        _coercesController = coercesController;
        _comparer = comparer ?? EqualityComparer<TValue>.Default;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        _set(ctrl, _get(el));
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
        var nv = _get(newEl);
        if (_comparer.Equals(_get(oldEl), nv)) return;

        if (_coercesController(ctrl, nv))
            ReactorBinding.WriteSuppressed(ctrl, () => _set(ctrl, nv));
        else
            _set(ctrl, nv);
    }
}

internal sealed class ImperativePropEntry<TElement, TControl> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Action<TControl, TElement> _mount;
    private readonly Action<TControl, TElement, TElement> _update;

    public ImperativePropEntry(
        Action<TControl, TElement> mount,
        Action<TControl, TElement, TElement> update)
    {
        _mount = mount;
        _update = update;
    }

    public override void Mount(TControl ctrl, TElement el) => _mount(ctrl, el);
    public override void Update(TControl ctrl, TElement oldEl, TElement newEl) => _update(ctrl, oldEl, newEl);
}

internal sealed class ImperativeBridgedPropEntry<TElement, TControl> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Action<MountContext, TControl, TElement> _mount;
    private readonly Action<UpdateContext, TControl, TElement, TElement> _update;
    private readonly Action<UnmountContext, TControl>? _unmount;

    public ImperativeBridgedPropEntry(
        Action<MountContext, TControl, TElement> mount,
        Action<UpdateContext, TControl, TElement, TElement> update,
        Action<UnmountContext, TControl>? unmount = null)
    {
        _mount = mount;
        _update = update;
        _unmount = unmount;
    }

    public override void Mount(TControl ctrl, TElement el)
        => throw new InvalidOperationException(
            "ImperativeBridged entry requires MountContext — descriptor dispatch must use the context-carrying overload.");
    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
        => throw new InvalidOperationException(
            "ImperativeBridged entry requires UpdateContext — descriptor dispatch must use the context-carrying overload.");

    public override void Mount(in MountContext ctx, TControl ctrl, TElement el) => _mount(ctx, ctrl, el);
    public override void Update(in UpdateContext ctx, TControl ctrl, TElement oldEl, TElement newEl)
        => _update(ctx, ctrl, oldEl, newEl);

    internal override bool HasUnmount => _unmount is not null;
    internal override void Unmount(in UnmountContext ctx, TControl ctrl) => _unmount?.Invoke(ctx, ctrl);
}

internal sealed class OneWayBridgedPropEntry<TElement, TControl, TValue> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    private readonly Func<TElement, TValue> _get;
    private readonly OneWayBridgedSetter<TControl, TValue> _set;
    private readonly Func<TElement, bool> _shouldWrite;
    private readonly IEqualityComparer<TValue> _comparer;

    public OneWayBridgedPropEntry(
        Func<TElement, TValue> get,
        OneWayBridgedSetter<TControl, TValue> set,
        Func<TElement, bool> shouldWrite,
        IEqualityComparer<TValue>? comparer = null)
    {
        _get = get;
        _set = set;
        _shouldWrite = shouldWrite;
        _comparer = comparer ?? EqualityComparer<TValue>.Default;
    }

    public override void Mount(TControl ctrl, TElement el)
        => throw new InvalidOperationException(
            "OneWayBridged entry requires MountContext — descriptor dispatch must use the context-carrying overload.");
    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
        => throw new InvalidOperationException(
            "OneWayBridged entry requires UpdateContext — descriptor dispatch must use the context-carrying overload.");

    public override void Mount(in MountContext ctx, TControl ctrl, TElement el)
    {
        if (!_shouldWrite(el)) return;
        _set(ctrl, _get(el), ctx.Reconciler, ctx.RequestRerender);
    }

    public override void Update(in UpdateContext ctx, TControl ctrl, TElement oldEl, TElement newEl)
    {
        if (!_shouldWrite(newEl)) return;
        var nv = _get(newEl);
        if (!_shouldWrite(oldEl) || !_comparer.Equals(_get(oldEl), nv))
            _set(ctrl, nv, ctx.Reconciler, ctx.RequestRerender);
    }
}

public delegate void OneWayBridgedSetter<in TControl, in TValue>(
    TControl ctrl, TValue value, Reconciler reconciler, Action requestRerender)
    where TControl : FrameworkElement;
internal sealed class CollectionDiffControlledPropEntry<TElement, TControl, TPayload, TItem, TKey, TDelegate> : PropEntry<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
    where TPayload : class, new()
    where TKey : notnull
    where TDelegate : Delegate
{
    private readonly Func<TElement, IReadOnlyList<TItem>> _get;
    private readonly Func<TControl, IList<TItem>> _getVector;
    private readonly Func<TItem, TKey> _key;
    private readonly Action<TControl, TDelegate> _subscribe;
    private readonly Func<TElement, Delegate?> _callbackPresent;
    private readonly TDelegate _trampoline;
    private readonly Func<TPayload, bool> _slotIsNull;
    private readonly Action<TPayload, TDelegate> _setSlot;
    private readonly IEqualityComparer<TKey> _keyComparer;

    public CollectionDiffControlledPropEntry(
        Func<TElement, IReadOnlyList<TItem>> get,
        Func<TControl, IList<TItem>> getVector,
        Func<TItem, TKey> key,
        Action<TControl, TDelegate> subscribe,
        Func<TElement, Delegate?> callbackPresent,
        TDelegate trampoline,
        Func<TPayload, bool> slotIsNull,
        Action<TPayload, TDelegate> setSlot,
        IEqualityComparer<TKey>? keyComparer = null)
    {
        _get = get;
        _getVector = getVector;
        _key = key;
        _subscribe = subscribe;
        _callbackPresent = callbackPresent;
        _trampoline = trampoline;
        _slotIsNull = slotIsNull;
        _setSlot = setSlot;
        _keyComparer = keyComparer ?? EqualityComparer<TKey>.Default;
    }

    public override void Mount(TControl ctrl, TElement el)
    {
        var items = _get(el);
        var vec = _getVector(ctrl);
        if (vec.Count > 0) vec.Clear();
        for (int i = 0; i < items.Count; i++) vec.Add(items[i]);
    }

    public override void Update(TControl ctrl, TElement oldEl, TElement newEl)
    {
        var oldItems = _get(oldEl);
        var newItems = _get(newEl);

        if (ReferenceEquals(oldItems, newItems)) return;

        var newKeys = new HashSet<TKey>(newItems.Count, _keyComparer);
        for (int i = 0; i < newItems.Count; i++) newKeys.Add(_key(newItems[i]));

        var vec = _getVector(ctrl);
        ReactorBinding.WriteSuppressed(ctrl, () =>
        {

        for (int i = vec.Count - 1; i >= 0; i--)
        {
            if (!newKeys.Contains(_key(vec[i])))
                vec.RemoveAt(i);
        }

        var presentKeys = new HashSet<TKey>(vec.Count, _keyComparer);
        for (int i = 0; i < vec.Count; i++) presentKeys.Add(_key(vec[i]));
        for (int i = 0; i < newItems.Count; i++)
        {
            var k = _key(newItems[i]);
            if (presentKeys.Add(k)) vec.Add(newItems[i]);
        }
        });
    }

    public override void EnsureSubscribed(
        ReactorBinding<TElement> binding,
        TControl ctrl,
        TElement el)
    {
        if (_callbackPresent(el) is null) return;
        var payload = ProtocolState.GetPayload<TPayload>(ctrl);
        if (!_slotIsNull(payload)) return;
        _setSlot(payload, _trampoline);
        _subscribe(ctrl, _trampoline);
    }
}
