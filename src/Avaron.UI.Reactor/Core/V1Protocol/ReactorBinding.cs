using System.Windows.Input;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

/// <summary>
/// Imperative bridge used by hand-coded WPF control handlers.  Reference calls
/// are declarative at the edge level: the target property is updated when the
/// referenced element mounts, is replaced, or unmounts.
/// </summary>
public readonly struct ReactorBinding<TElement>
    where TElement : Element
{
    private const int ReferenceSlotBase = 100_000;

    private readonly BindingSlots _slots;

    private readonly FrameworkElement _control;
    private readonly TElement _element;

    internal ReactorBinding(FrameworkElement control, TElement element)
    {
        _control = control ?? throw new ArgumentNullException(nameof(control));
        _element = element ?? throw new ArgumentNullException(nameof(element));
        _slots = new BindingSlots();
        ProtocolState.SetCurrent(control, element);
    }

    /// <summary>The native control the binding is anchored to.</summary>
    public FrameworkElement Control => _control;

    /// <summary>
    /// Binds a scalar property to a typed element reference.  The setter is
    /// called with <c>null</c> when the target is unresolved or unmounted.
    /// </summary>
    public void Reference<TTarget>(
        Func<TElement, ElementRef<TTarget>?> get,
        Action<FrameworkElement, TTarget?> set)
        where TTarget : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);

        var slot = ReferenceSlotBase + _slots.Reference++;
        var cell = get(_element)?.Inner;
        ReferenceEdgeWiring.WireReferenceEdge(
            _control,
            slot,
            cell,
            (control, target) => set(control, target as TTarget));
    }

    /// <summary>
    /// Binds a list property to typed element references.  Unresolved entries
    /// are omitted and resolved entries keep their authored order.
    /// </summary>
    public void ReferenceList<TTarget>(
        Func<TElement, IReadOnlyList<ElementRef<TTarget>>?> get,
        Action<FrameworkElement, IReadOnlyList<TTarget>> apply)
        where TTarget : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(apply);

        var slot = ReferenceSlotBase + _slots.Reference++;
        var element = _element;
        var refs = get(element);
        List<ElementRef>? cells = null;
        if (refs is not null)
        {
            cells = new(refs.Count);
            foreach (var reference in refs)
                if (reference is not null)
                    cells.Add(reference.Inner);
        }

        ReferenceEdgeWiring.WireReferenceListEdge(
            _control,
            slot,
            cells,
            control =>
            {
                var live = get(element);
                if (live is null || live.Count == 0)
                {
                    apply(control, Array.Empty<TTarget>());
                    return;
                }

                var resolved = new List<TTarget>(live.Count);
                foreach (var reference in live)
                    if (reference?.Inner.Current is TTarget target)
                        resolved.Add(target);
                apply(control, resolved);
            },
            clearTarget: control => apply(control, Array.Empty<TTarget>()));
    }

    public void OnPointerPressed(Action<TElement, PointerRoutedEventArgs> handler) =>
        Wire(UIElement.MouseDownEvent, state => new MouseButtonEventHandler((_, e) =>
            Dispatch(state, handler, new PointerRoutedEventArgs(e))));

    public void OnPointerMoved(Action<TElement, PointerRoutedEventArgs> handler) =>
        Wire(UIElement.MouseMoveEvent, state => new MouseEventHandler((_, e) =>
            Dispatch(state, handler, new PointerRoutedEventArgs(e))));

    public void OnPointerReleased(Action<TElement, PointerRoutedEventArgs> handler) =>
        Wire(UIElement.MouseUpEvent, state => new MouseButtonEventHandler((_, e) =>
            Dispatch(state, handler, new PointerRoutedEventArgs(e))));

    public void OnPointerEntered(Action<TElement, PointerRoutedEventArgs> handler) =>
        Wire(UIElement.MouseEnterEvent, state => new MouseEventHandler((_, e) =>
            Dispatch(state, handler, new PointerRoutedEventArgs(e))));

    public void OnPointerExited(Action<TElement, PointerRoutedEventArgs> handler) =>
        Wire(UIElement.MouseLeaveEvent, state => new MouseEventHandler((_, e) =>
            Dispatch(state, handler, new PointerRoutedEventArgs(e))));

    public void OnPointerCaptureLost(Action<TElement, PointerRoutedEventArgs> handler) =>
        Wire(UIElement.LostMouseCaptureEvent, state => new MouseEventHandler((_, e) =>
            Dispatch(state, handler, new PointerRoutedEventArgs(e))));

    public void OnPointerWheelChanged(Action<TElement, PointerRoutedEventArgs> handler) =>
        Wire(UIElement.MouseWheelEvent, state => new MouseWheelEventHandler((_, e) =>
            Dispatch(state, handler, new PointerRoutedEventArgs(e))));

    public void OnTapped(Action<TElement, TappedRoutedEventArgs> handler) =>
        Wire(UIElement.MouseLeftButtonUpEvent, state => new MouseButtonEventHandler((_, e) =>
            Dispatch(state, handler, new TappedRoutedEventArgs(e))));

    public void OnDoubleTapped(Action<TElement, DoubleTappedRoutedEventArgs> handler) =>
        Wire(UIElement.MouseLeftButtonDownEvent, state => new MouseButtonEventHandler((_, e) =>
        {
            if (e.ClickCount == 2)
                Dispatch(state, handler, new DoubleTappedRoutedEventArgs(e));
        }));

    public void OnRightTapped(Action<TElement, RightTappedRoutedEventArgs> handler) =>
        Wire(UIElement.MouseRightButtonUpEvent, state => new MouseButtonEventHandler((_, e) =>
            Dispatch(state, handler, new RightTappedRoutedEventArgs(e))));

    public void OnHolding(Action<TElement, HoldingRoutedEventArgs> handler) =>
        Wire(UIElement.MouseDownEvent, state => new MouseButtonEventHandler((_, e) =>
            Dispatch(state, handler, new HoldingRoutedEventArgs(e))));

    public void OnKeyDown(Action<TElement, KeyRoutedEventArgs> handler) =>
        Wire(UIElement.KeyDownEvent, state => new KeyEventHandler((_, e) => Dispatch(state, handler, new KeyRoutedEventArgs(e))));

    public void OnKeyUp(Action<TElement, KeyRoutedEventArgs> handler) =>
        Wire(UIElement.KeyUpEvent, state => new KeyEventHandler((_, e) => Dispatch(state, handler, new KeyRoutedEventArgs(e))));

    public void OnGotFocus(Action<TElement, RoutedEventArgs> handler) =>
        Wire(UIElement.GotFocusEvent, state => new RoutedEventHandler((_, e) => Dispatch(state, handler, e)));

    public void OnLostFocus(Action<TElement, RoutedEventArgs> handler) =>
        Wire(UIElement.LostFocusEvent, state => new RoutedEventHandler((_, e) => Dispatch(state, handler, e)));

    public void OnCustomEvent<TArgs>(Action<FrameworkElement, EventHandler<TArgs>> subscribe,
        Action<FrameworkElement, EventHandler<TArgs>> unsubscribe, Action<TElement, TArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        ArgumentNullException.ThrowIfNull(handler);
        var control = _control;
        var state = ProtocolState.Get(control);
        var slot = _slots.Event++;
        if (state.Unsubscribe.Remove(slot, out var detach))
            detach();
        EventHandler<TArgs> callback = (_, args) => Dispatch(state, handler, args);
        subscribe(control, callback);
        state.Unsubscribe.Add(slot, () => unsubscribe(control, callback));
    }

    public void WriteSuppressed(Action mutate) => Core.ReactorBinding.WriteSuppressed(_control, mutate);

    private void Wire(RoutedEvent routedEvent, Func<ProtocolState, Delegate> create)
    {
        var control = _control;
        var state = ProtocolState.Get(control);
        var slot = _slots.Event++;
        if (state.Unsubscribe.Remove(slot, out var detach))
            detach();
        var handler = create(state);
        control.AddHandler(routedEvent, handler, true);
        state.Unsubscribe.Add(slot, () => control.RemoveHandler(routedEvent, handler));
    }

    private static void Dispatch<TArgs>(ProtocolState state, Action<TElement, TArgs> handler, TArgs args)
    {
        if (state.SuppressDepth == 0 && state.Current is TElement current)
            handler(current, args);
    }

    private sealed class BindingSlots
    {
        internal int Reference;
        internal int Event;
    }
}
