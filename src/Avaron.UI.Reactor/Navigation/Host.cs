using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor;

public sealed record NavigationHostElement(object NavigationHandle, Func<object, Element> RouteMap) : WpfElement
{
    public NavigationTransition Transition { get; init; } = NavigationTransition.Default;
    public NavigationCacheMode CacheMode { get; init; } = NavigationCacheMode.Disabled;
    public int CacheSize { get; init; } = 10;
    internal object Route { get; } = ((INavigationHandle)NavigationHandle).CurrentRoute;
    public override IReadOnlyList<Element> Children => [RouteMap(Route)];
    internal override FrameworkElement Create() => new Border();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (previous is not NavigationHostElement old || Equals(old.Route, Route)) return;
        var handle = (INavigationHandle)NavigationHandle;
        var transition = handle.PendingTransitionOverride ?? Transition;
        handle.PendingTransitionOverride = null;
        if (transition is SuppressTransition || !SystemParameters.ClientAreaAnimation) return;
        var duration = transition is FadeTransition { Duration: { } d } ? d : TimeSpan.FromMilliseconds(160);
        control.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duration) { FillBehavior = FillBehavior.Stop });
    }
}

public static partial class Factories
{
    public static NavigationHostElement NavigationHost<TRoute>(NavigationHandle<TRoute> nav, Func<TRoute, Element> routeMap)
        where TRoute : notnull
    {
        ArgumentNullException.ThrowIfNull(nav);
        ArgumentNullException.ThrowIfNull(routeMap);
        return new NavigationHostElement(nav, route =>
        {
            var page = routeMap((TRoute)route);
            return page.Key is null ? page.WithKey($"{route.GetType().FullName}:{route}") : page;
        }).Provide(NavigationContext<TRoute>.Instance, nav);
    }
}

public sealed partial class RenderContext
{
    public NavigationHandle<TRoute> UseNavigation<TRoute>(TRoute initial) where TRoute : notnull
    {
        var stack = UseMemo(() => new NavigationStack<TRoute>(initial));
        var handle = UseMemo(() => new NavigationHandle<TRoute>(stack));
        stack.OnChanged = requestRender;
        UseEffect(() => () => stack.Detach());
        return handle;
    }

    public NavigationHandle<TRoute> UseNavigation<TRoute>() where TRoute : notnull =>
        UseContext(NavigationContext<TRoute>.Instance) ??
        throw new InvalidOperationException($"No NavigationHost provides a handle for {typeof(TRoute).Name}.");
}

public abstract partial class Component
{
    protected NavigationHandle<TRoute> UseNavigation<TRoute>(TRoute initial) where TRoute : notnull => Hooks.UseNavigation(initial);
    protected NavigationHandle<TRoute> UseNavigation<TRoute>() where TRoute : notnull => Hooks.UseNavigation<TRoute>();
}
