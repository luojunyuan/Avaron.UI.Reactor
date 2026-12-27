using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor;

internal sealed record NavigationCallbacks(
    Action<NavigatingToContext>? Entering,
    Action<NavigatedToContext>? Entered,
    Action<NavigatingFromContext>? Leaving,
    Action<NavigatedFromContext>? Left);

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

internal sealed partial class Reconciler
{
    private static IEnumerable<NavigationCallbacks> PageHooks(MountedNode root)
    {
        if (root.ComponentContext?.NavigationCallbacks is { } callbacks) yield return callbacks;
        foreach (var child in root.Children)
            if (child.Element is not NavigationHostElement)
                foreach (var hooks in PageHooks(child)) yield return hooks;
    }

    private sealed class NavigationBinding(MountedNode host, INavigationHandle handle)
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
            node.Navigation?.Detach();
            node.Navigation = new NavigationBinding(node, (INavigationHandle)next.NavigationHandle);
            node.Navigation.Attach();
        }
        if (previous == null || Equals(previous.Route, next.Route))
        {
            ReconcileChildren(node, context);
            return;
        }

        var oldHooks = PageHooks(node).ToArray();
        var checkpoint = _contextsRenderedThisPass.Count;
        var candidate = ReconcileNode(null, next.RouteMap(next.Route), context);
        var hooks = PageHooks(candidate).ToArray();
        var mode = node.Navigation!.Mode;
        node.Navigation.Mode = NavigationMode.Push;
        var entering = new NavigatingToContext(next.Route, previous.Route, mode);
        foreach (var callback in hooks)
        {
            callback.Entering?.Invoke(entering);
            if (!entering.IsCancelled) continue;
            _contextsRenderedThisPass.RemoveRange(checkpoint, _contextsRenderedThisPass.Count - checkpoint);
            Release(candidate);
            node.Element = previous;
            NavigationDiagnostics.OnNavigationCancelled(previous.Route, next.Route, mode, "destination guard");
            return;
        }
        var oldChildren = node.Children;
        node.Children = [candidate];
        SynchronizeVisualChildren(node, oldChildren, node.Children);
        foreach (var old in oldChildren) Release(old);
        var arrived = new NavigatedToContext(next.Route, previous.Route, mode);
        foreach (var hook in hooks) hook.Entered?.Invoke(arrived);
        var left = new NavigatedFromContext(previous.Route, next.Route, mode);
        foreach (var hook in oldHooks) hook.Left?.Invoke(left);
    }
}
