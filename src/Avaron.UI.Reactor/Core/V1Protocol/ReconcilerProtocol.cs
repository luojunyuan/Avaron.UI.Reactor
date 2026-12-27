using System.Windows;
using Avaron.UI.Reactor.Core;
using Avaron.UI.Reactor.Core.V1Protocol;

namespace Avaron.UI.Reactor;

public sealed partial class Reconciler
{
    private readonly Dictionary<Type, IHandlerEntry> _handlers = [];
    private readonly Dictionary<Type, IHandlerEntry> _baseHandlers = [];
    private readonly Dictionary<Func<IHandlerEntry>, IHandlerEntry> _globalHandlers = [];
    private readonly Dictionary<FrameworkElement, Action> _poolReturns = new(ReferenceEqualityComparer.Instance);

    public ElementPool Pool { get; } = new();

    public void RegisterHandler<TElement, TControl>(IElementHandler<TElement, TControl> handler)
        where TElement : Element where TControl : FrameworkElement =>
        _handlers.Add(typeof(TElement), new HandlerEntry<TElement, TControl>(handler));

    public void RegisterHandlerForDerivedTypes<TBase, TControl>(IElementHandler<TBase, TControl> handler)
        where TBase : Element where TControl : FrameworkElement =>
        _baseHandlers.Add(typeof(TBase), new HandlerEntry<TBase, TControl>(handler));

    internal bool IsElementTypeRegistered(Type type) => ResolveProtocolHandler(type) is not null;

    private IHandlerEntry? ResolveProtocolHandler(Type type)
    {
        if (_handlers.TryGetValue(type, out var entry))
            return entry;

        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
        {
            if (_baseHandlers.TryGetValue(parent, out entry))
                return entry;
        }

        if (ControlRegistry.Resolve(type) is not { } factory)
            return null;
        if (!_globalHandlers.TryGetValue(factory, out entry))
            _globalHandlers.Add(factory, entry = factory());
        return entry;
    }

    public T RentControl<T>(PoolPolicy<T>? policy = null, Func<T>? factory = null) where T : class, new()
    {
        foreach (var (control, release) in _poolReturns.ToArray())
        {
            if (ElementPool.IsDetached(control))
            {
                _poolReturns.Remove(control);
                release();
            }
        }

        if (policy?.IsPoolable != false && Pool.TryRent(typeof(T)) is T pooled)
            return pooled;
        return factory is null ? new T() : factory();
    }

    public void ReturnControl<T>(T control, PoolPolicy<T>? policy = null) where T : class
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control is not FrameworkElement native || policy?.IsPoolable == false || !Pool.Enabled)
            return;

        _poolReturns.TryAdd(native, () =>
        {
            policy?.Reset?.Invoke(control);
            Pool.Return(native);
        });
    }

    public static void ApplySetters<T>(Action<T>[] setters, T control) where T : class
    {
        foreach (var setter in setters)
            setter(control);
    }

    internal sealed class ProtocolChildScope
    {
        private readonly Dictionary<UIElement, (MountedNode Node, Action<UIElement>? Replace)> _individual = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<object, (List<MountedNode> Nodes, Action<IReadOnlyList<UIElement>>? Present)> _groups = new(ReferenceEqualityComparer.Instance);

        internal UIElement? Reconcile(Reconciler owner, UIElement? existing, Element? element, RenderContext? context,
            Action<UIElement>? replace = null)
        {
            MountedNode? previous = null;
            if (existing is not null && _individual.Remove(existing, out var removed))
                previous = removed.Node;

            if (element is null)
            {
                if (previous is not null)
                    owner.Release(previous);
                return null;
            }

            var next = owner.ReconcileNode(previous, element, context);
            _individual.Add(next.Control, (next, replace));
            return next.Control;
        }

        internal IReadOnlyList<UIElement> Reconcile(Reconciler owner, object slot, IReadOnlyList<Element> children, RenderContext? context,
            Action<IReadOnlyList<UIElement>>? present)
        {
            var old = _groups.TryGetValue(slot, out var group) ? group.Nodes : [];

            var keyed = old.Where(static node => node.Element.Key is not null)
                .ToDictionary(static node => node.Element.Key!, StringComparer.Ordinal);
            var unkeyed = new Queue<MountedNode>(old.Where(static node => node.Element.Key is null));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var child in children)
            {
                if (child.Key is { } key && !seen.Add(key))
                    throw new InvalidOperationException($"Duplicate element key '{key}' among siblings.");
            }

            var next = new List<MountedNode>(children.Count);
            foreach (var child in children)
            {
                MountedNode? matched;
                if (child.Key is { } key)
                    keyed.Remove(key, out matched);
                else
                    unkeyed.TryDequeue(out matched);

                next.Add(owner.ReconcileNode(matched, child, context));
            }

            foreach (var remaining in keyed.Values.Concat(unkeyed))
                owner.Release(remaining);

            _groups[slot] = (next, present);
            return next.Select(static node => (UIElement)node.Control).ToArray();
        }

        internal IEnumerable<MountedNode> Nodes => _individual.Values.Select(static entry => entry.Node).Concat(_groups.Values.SelectMany(static group => group.Nodes));

        internal void Refresh(Reconciler owner)
        {
            foreach (var (previous, entry) in _individual.ToArray())
            {
                owner.RenderDirty(entry.Node);
                if (ReferenceEquals(previous, entry.Node.Control))
                    continue;

                _individual.Remove(previous);
                _individual.Add(entry.Node.Control, entry);
                entry.Replace?.Invoke(entry.Node.Control);
            }

            foreach (var group in _groups.Values)
            {
                var changed = false;
                foreach (var node in group.Nodes)
                {
                    var previous = node.Control;
                    owner.RenderDirty(node);
                    changed |= !ReferenceEquals(previous, node.Control);
                }

                if (changed)
                    group.Present?.Invoke(group.Nodes.Select(static node => (UIElement)node.Control).ToArray());
            }
        }

        internal void Release(Reconciler owner)
        {
            foreach (var node in Nodes)
                owner.Release(node);
            _individual.Clear();
            _groups.Clear();
        }
    }
}
