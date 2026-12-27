using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

/// <summary>
/// Declarative description of reference properties on a WPF control.
///
/// The WPF port keeps the reference part of the descriptor protocol small: the
/// three builders below register edges, and the lifecycle methods apply those
/// edges to a control.  A referenced control may mount before or after its
/// referrer; <see cref="ReferenceEdgeWiring"/> handles both orders.
/// </summary>
public sealed class ControlDescriptor<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement, new()
{
    private const int DescriptorReferenceSlotBase = 300_000;
    private readonly List<IReferenceEntry<TElement, TControl>> _references = [];
    private int _referenceSlotCount;

    /// <summary>Optional control factory.  When omitted, <c>new TControl()</c> is used.</summary>
    public Func<TControl>? Factory { get; init; }

    /// <summary>
    /// Adds an untyped reference property.  The setter receives the currently
    /// mounted target and is called with <c>null</c> when it is unresolved or
    /// unmounted.
    /// </summary>
    public ControlDescriptor<TElement, TControl> Reference(
        Func<TElement, ElementRef> get,
        Action<TControl, FrameworkElement> set)
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);
        _references.Add(new UntypedReferenceEntry<TElement, TControl>(
            get, set, DescriptorReferenceSlotBase + _referenceSlotCount++));
        return this;
    }

    /// <summary>Adds a scalar property backed by a typed element reference.</summary>
    public ControlDescriptor<TElement, TControl> Reference<TTarget>(
        Func<TElement, ElementRef<TTarget>> get,
        Action<TControl, TTarget> set)
        where TTarget : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);
        _references.Add(new TypedReferenceEntry<TElement, TControl, TTarget>(
            get, set, DescriptorReferenceSlotBase + _referenceSlotCount++));
        return this;
    }

    /// <summary>Adds a list property backed by typed element references.</summary>
    public ControlDescriptor<TElement, TControl> ReferenceList<TTarget>(
        Func<TElement, IReadOnlyList<ElementRef<TTarget>>> get,
        Action<TControl, IReadOnlyList<TTarget>> apply)
        where TTarget : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(apply);
        _references.Add(new ListReferenceEntry<TElement, TControl, TTarget>(
            get, apply, DescriptorReferenceSlotBase + _referenceSlotCount++));
        return this;
    }

    /// <summary>
    /// Creates and mounts a control using the descriptor.  This convenience is
    /// also used by custom WPF handlers that do not need a separate registry.
    /// </summary>
    public TControl Mount(TElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var control = Factory?.Invoke() ?? new TControl();
        Mount(control, element);
        return control;
    }

    /// <summary>Mounts the descriptor against an existing control instance.</summary>
    public void Mount(TControl control, TElement element)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(element);
        foreach (var reference in _references)
            reference.Wire(control, element);
    }

    /// <summary>Rebinds all edges after an element record is replaced.</summary>
    public void Update(TControl control, TElement previous, TElement next)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(next);
        foreach (var reference in _references)
            reference.Wire(control, next);
    }

    /// <summary>
    /// Unmounts the descriptor and removes every cell subscription.  Target
    /// properties are cleared before the control can be reused.
    /// </summary>
    public void Unmount(TControl control)
    {
        ArgumentNullException.ThrowIfNull(control);
        ReferenceEdgeWiring.TeardownReferenceEdges(control);
    }

    internal Type ElementType => typeof(TElement);

    internal FrameworkElement CreateRegisteredControl() => Factory?.Invoke() ?? new TControl();

    internal void MountRegisteredControl(FrameworkElement control, Element element)
    {
        Mount((TControl)control, (TElement)element);
    }

    internal void UpdateRegisteredControl(FrameworkElement control, Element previous, Element next)
    {
        Update((TControl)control, (TElement)previous, (TElement)next);
    }

    internal void UnmountRegisteredControl(FrameworkElement control)
    {
        Unmount((TControl)control);
    }

    private interface IReferenceEntry<in TRecord, in TNative>
        where TRecord : Element
        where TNative : FrameworkElement
    {
        void Wire(TNative control, TRecord element);
    }

    private sealed class UntypedReferenceEntry<TRecord, TNative>(
        Func<TRecord, ElementRef> get,
        Action<TNative, FrameworkElement> set,
        int slot) : IReferenceEntry<TRecord, TNative>
        where TRecord : Element
        where TNative : FrameworkElement
    {
        public void Wire(TNative control, TRecord element)
        {
            var cell = get(element);
            ReferenceEdgeWiring.WireReferenceEdge(
                control,
                slot,
                cell,
                (native, target) => set((TNative)native, (FrameworkElement?)target!));
        }
    }

    private sealed class TypedReferenceEntry<TRecord, TNative, TTarget>(
        Func<TRecord, ElementRef<TTarget>> get,
        Action<TNative, TTarget> set,
        int slot) : IReferenceEntry<TRecord, TNative>
        where TRecord : Element
        where TNative : FrameworkElement
        where TTarget : FrameworkElement
    {
        public void Wire(TNative control, TRecord element)
        {
            var cell = get(element)?.Inner;
            ReferenceEdgeWiring.WireReferenceEdge(
                control,
                slot,
                cell,
                (native, target) => set((TNative)native, (TTarget?)target!));
        }
    }

    private sealed class ListReferenceEntry<TRecord, TNative, TTarget>(
        Func<TRecord, IReadOnlyList<ElementRef<TTarget>>> get,
        Action<TNative, IReadOnlyList<TTarget>> apply,
        int slot) : IReferenceEntry<TRecord, TNative>
        where TRecord : Element
        where TNative : FrameworkElement
        where TTarget : FrameworkElement
    {
        public void Wire(TNative control, TRecord element)
        {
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
                control,
                slot,
                cells,
                native =>
                {
                    var live = get(element);
                    if (live is null || live.Count == 0)
                    {
                        apply((TNative)native, Array.Empty<TTarget>());
                        return;
                    }

                    var resolved = new List<TTarget>(live.Count);
                    foreach (var reference in live)
                        if (reference?.Inner.Current is TTarget target)
                            resolved.Add(target);
                    apply((TNative)native, resolved);
                },
                clearTarget: native => apply((TNative)native, Array.Empty<TTarget>()));
        }
    }
}

/// <summary>Internal non-generic lifecycle used by the WPF reconciler registry.</summary>
internal interface IControlDescriptorLifecycle
{
    Type ElementType { get; }
    FrameworkElement Create();
    void Mount(FrameworkElement control, Element element);
    void Update(FrameworkElement control, Element previous, Element next);
    void Unmount(FrameworkElement control);
}

internal sealed class ControlDescriptorLifecycle<TElement, TControl>(
    ControlDescriptor<TElement, TControl> descriptor) : IControlDescriptorLifecycle
    where TElement : Element
    where TControl : FrameworkElement, new()
{
    public Type ElementType => typeof(TElement);
    public FrameworkElement Create() => descriptor.CreateRegisteredControl();
    public void Mount(FrameworkElement control, Element element) => descriptor.MountRegisteredControl(control, element);
    public void Update(FrameworkElement control, Element previous, Element next) =>
        descriptor.UpdateRegisteredControl(control, previous, next);
    public void Unmount(FrameworkElement control) => descriptor.UnmountRegisteredControl(control);
}

/// <summary>
/// Registry that connects application-defined element records to WPF control
/// descriptors.  Registration is process-wide, matching the static control
/// catalog used by the upstream handler protocol.
/// </summary>
public static class ControlRegistry
{
    private static readonly object s_gate = new();
    private static readonly Dictionary<Type, IControlDescriptorLifecycle> s_descriptors = [];

    /// <summary>Registers or replaces the descriptor for an element record type.</summary>
    public static void Register<TElement, TControl>(ControlDescriptor<TElement, TControl> descriptor)
        where TElement : Element
        where TControl : FrameworkElement, new()
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        lock (s_gate)
            s_descriptors[typeof(TElement)] = new ControlDescriptorLifecycle<TElement, TControl>(descriptor);
    }

    /// <summary>Builds and registers a descriptor for future mounts.</summary>
    public static void Register<TElement, TControl>(Func<ControlDescriptor<TElement, TControl>> factory)
        where TElement : Element
        where TControl : FrameworkElement, new()
    {
        ArgumentNullException.ThrowIfNull(factory);
        Register(factory());
    }

    /// <summary>Removes a descriptor from the registry.</summary>
    public static bool Unregister<TElement>() where TElement : Element
    {
        lock (s_gate)
            return s_descriptors.Remove(typeof(TElement));
    }

    internal static bool TryGet(Element element, out IControlDescriptorLifecycle descriptor)
    {
        lock (s_gate)
            return s_descriptors.TryGetValue(element.GetType(), out descriptor!);
    }
}

/// <summary>
/// Small lifecycle adapter for code that prefers a handler object over calling
/// the descriptor's convenience methods directly.
/// </summary>
public sealed class DescriptorHandler<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement, new()
{
    private readonly ControlDescriptor<TElement, TControl> _descriptor;

    public DescriptorHandler(ControlDescriptor<TElement, TControl> descriptor)
    {
        _descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
    }

    public ControlDescriptor<TElement, TControl> Descriptor => _descriptor;

    public TControl Mount(TElement element) => _descriptor.Mount(element);

    public void Update(TControl control, TElement previous, TElement next) =>
        _descriptor.Update(control, previous, next);

    public void Unmount(TControl control) => _descriptor.Unmount(control);
}
