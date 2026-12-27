using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor;

internal sealed record NavigationCallbacks(
    Action<NavigatingToContext>? Entering,
    Action<NavigatedToContext>? Entered,
    Action<NavigatingFromContext>? Leaving,
    Action<NavigatedFromContext>? Left);

/// <summary>
/// LRU storage for mounted WPF route trees.  A cached entry keeps its mounted
/// node and control detached from the visual tree, so returning to the route
/// restores component state instead of mounting a new subtree.
/// </summary>
internal sealed class NavigationPageCache
{
    private sealed record Entry(Reconciler.MountedNode Node, NavigationCacheMode Mode, long Stamp);

    private readonly Dictionary<object, Entry> _entries = [];
    private long _stamp;

    internal int Count => _entries.Count;

    internal bool TryTake(object route, out Reconciler.MountedNode node)
    {
        if (_entries.Remove(route, out var entry))
        {
            node = entry.Node;
            return true;
        }

        node = null!;
        return false;
    }

    internal void Add(object route, Reconciler.MountedNode node, NavigationCacheMode mode,
        int maxSize, List<Reconciler.MountedNode> evicted)
    {
        if (_entries.Remove(route, out var replaced))
            evicted.Add(replaced.Node);

        _entries[route] = new(node, mode, ++_stamp);
        EvictTo(maxSize, evicted);
    }

    internal void SetMaxSize(int maxSize, List<Reconciler.MountedNode> evicted) => EvictTo(maxSize, evicted);

    internal void SetMode(NavigationCacheMode mode)
    {
        if (_entries.Count == 0)
            return;

        foreach (var (route, entry) in _entries.ToArray())
            _entries[route] = entry with { Mode = mode };
    }

    internal void Clear(List<Reconciler.MountedNode> evicted)
    {
        foreach (var entry in _entries.Values)
            evicted.Add(entry.Node);
        _entries.Clear();
    }

    private void EvictTo(int maxSize, List<Reconciler.MountedNode> evicted)
    {
        while (_entries.Count > Math.Max(0, maxSize))
        {
            object? lruRoute = null;
            var lruStamp = long.MaxValue;
            foreach (var (route, entry) in _entries)
            {
                if (entry.Mode == NavigationCacheMode.Required || entry.Stamp >= lruStamp)
                    continue;
                lruRoute = route;
                lruStamp = entry.Stamp;
            }

            if (lruRoute is null || !_entries.Remove(lruRoute, out var removed))
                break;
            evicted.Add(removed.Node);
        }
    }
}

public sealed partial class RenderContext
{
    internal NavigationCallbacks? NavigationCallbacks { get; private set; }

    public void UseNavigationLifecycle(Action<NavigatingToContext>? onNavigatingTo = null,
        Action<NavigatedToContext>? onNavigatedTo = null, Action<NavigatingFromContext>? onNavigatingFrom = null,
        Action<NavigatedFromContext>? onNavigatedFrom = null)
    {
        var slot = UseRef<NavigationCallbacks?>();
        slot.Current = NavigationCallbacks = new(onNavigatingTo, onNavigatedTo, onNavigatingFrom, onNavigatedFrom);
    }
}

public abstract partial class Component
{
    protected void UseNavigationLifecycle(Action<NavigatingToContext>? onNavigatingTo = null,
        Action<NavigatedToContext>? onNavigatedTo = null, Action<NavigatingFromContext>? onNavigatingFrom = null,
        Action<NavigatedFromContext>? onNavigatedFrom = null) =>
        Hooks.UseNavigationLifecycle(onNavigatingTo, onNavigatedTo, onNavigatingFrom, onNavigatedFrom);
}

public sealed partial class Reconciler
{
    private static IEnumerable<NavigationCallbacks> PageHooks(MountedNode root)
    {
        if (root.ComponentContext?.NavigationCallbacks is { } callbacks) yield return callbacks;
        foreach (var child in root.Children)
            if (child.Element is not NavigationHostElement)
                foreach (var hooks in PageHooks(child)) yield return hooks;
    }

    internal sealed class NavigationBinding(MountedNode host, INavigationHandle handle)
    {
        internal NavigationMode Mode = NavigationMode.Push;
        internal void Attach() => handle.LifecycleGuard = Leave;
        internal void Detach()
        {
            if (handle.LifecycleGuard == Leave) handle.LifecycleGuard = null;
        }
        private void Leave(NavigatingFromContext args)
        {
            foreach (var callback in PageHooks(host))
            {
                callback.Leaving?.Invoke(args);
                if (args.IsCancelled) return;
            }
            Mode = args.Mode;
        }
    }

    private void ReconcileNavigation(MountedNode node, NavigationHostElement next, NavigationHostElement? previous,
        RenderContext? context)
    {
        if (previous == null || !ReferenceEquals(previous.NavigationHandle, next.NavigationHandle))
        {
            if (node.NavigationCache is not null)
            {
                var released = new List<MountedNode>();
                node.NavigationCache.Clear(released);
                node.NavigationCache = null;
                foreach (var cached in released) Release(cached);
            }
            node.Navigation?.Detach();
            node.Navigation = new NavigationBinding(node, (INavigationHandle)next.NavigationHandle);
            node.Navigation.Attach();
        }

        var cache = node.NavigationCache;
        if (next.CacheMode == NavigationCacheMode.Disabled)
        {
            if (cache is not null)
            {
                var released = new List<MountedNode>();
                cache.Clear(released);
                node.NavigationCache = null;
                foreach (var cached in released) Release(cached);
            }
        }
        else
        {
            cache ??= node.NavigationCache = new NavigationPageCache();
            cache.SetMode(next.CacheMode);
            var evicted = new List<MountedNode>();
            cache.SetMaxSize(next.CacheSize, evicted);
            foreach (var cached in evicted) Release(cached);
        }

        if (previous == null || Equals(previous.Route, next.Route))
        {
            ReconcileChildren(node, context);
            return;
        }

        var oldHooks = PageHooks(node).ToArray();
        var checkpoint = _contextsRenderedThisPass.Count;
        var destination = next.RouteMap(next.Route);
        Reconciler.MountedNode? cachedNode = null;
        var wasCacheHit = cache is not null && cache.TryTake(next.Route, out cachedNode);
        var candidate = wasCacheHit
            ? ReconcileNode(cachedNode, destination, context)
            : ReconcileNode(null, destination, context);
        var hooks = PageHooks(candidate).ToArray();
        var mode = node.Navigation!.Mode;
        node.Navigation.Mode = NavigationMode.Push;
        var entering = new NavigatingToContext(next.Route, previous.Route, mode);
        foreach (var callback in hooks)
        {
            callback.Entering?.Invoke(entering);
            if (!entering.IsCancelled) continue;
            _contextsRenderedThisPass.RemoveRange(checkpoint, _contextsRenderedThisPass.Count - checkpoint);
            if (wasCacheHit && cache is not null)
            {
                var rejected = new List<MountedNode>();
                cache.Add(next.Route, candidate, next.CacheMode, next.CacheSize, rejected);
                foreach (var evicted in rejected) Release(evicted);
            }
            else
            {
                Release(candidate);
            }
            node.Element = previous;
            NavigationDiagnostics.OnNavigationCancelled(previous.Route, next.Route, mode, "destination guard");
            return;
        }
        var oldChildren = node.Children;
        node.Children = [candidate];
        SynchronizeVisualChildren(node, oldChildren, node.Children);
        var oldRoute = previous.Route;
        foreach (var old in oldChildren)
        {
            if (cache is not null && next.CacheMode != NavigationCacheMode.Disabled)
            {
                var evicted = new List<MountedNode>();
                cache.Add(oldRoute, old, next.CacheMode, next.CacheSize, evicted);
                foreach (var removed in evicted) Release(removed);
            }
            else
            {
                Release(old);
            }
        }
        var arrived = new NavigatedToContext(next.Route, previous.Route, mode);
        foreach (var hook in hooks) hook.Entered?.Invoke(arrived);
        var left = new NavigatedFromContext(previous.Route, next.Route, mode);
        foreach (var hook in oldHooks) hook.Left?.Invoke(left);
    }
}
