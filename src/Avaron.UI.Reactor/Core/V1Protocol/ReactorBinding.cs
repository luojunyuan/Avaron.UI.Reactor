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

    [ThreadStatic]
    private static int s_referenceSlotCount;

    private readonly FrameworkElement _control;
    private readonly TElement _element;

    internal ReactorBinding(FrameworkElement control, TElement element)
    {
        _control = control ?? throw new ArgumentNullException(nameof(control));
        _element = element ?? throw new ArgumentNullException(nameof(element));
        s_referenceSlotCount = 0;
    }

    /// <summary>The native control the binding is anchored to.</summary>
    public FrameworkElement Control => _control;

    /// <summary>
    /// Binds a scalar property to a typed element reference.  The setter is
    /// called with <c>null</c> when the target is unresolved or unmounted.
    /// </summary>
    public void Reference<TTarget>(
        Func<TElement, ElementRef<TTarget>> get,
        Action<FrameworkElement, TTarget> set)
        where TTarget : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);

        var slot = ReferenceSlotBase + s_referenceSlotCount++;
        var cell = get(_element)?.Inner;
        ReferenceEdgeWiring.WireReferenceEdge(
            _control,
            slot,
            cell,
            (control, target) => set(control, (TTarget?)target!));
    }

    /// <summary>
    /// Binds a list property to typed element references.  Unresolved entries
    /// are omitted and resolved entries keep their authored order.
    /// </summary>
    public void ReferenceList<TTarget>(
        Func<TElement, IReadOnlyList<ElementRef<TTarget>>> get,
        Action<FrameworkElement, IReadOnlyList<TTarget>> apply)
        where TTarget : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(apply);

        var slot = ReferenceSlotBase + s_referenceSlotCount++;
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
}
