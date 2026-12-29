using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor;

public sealed record NavigationHostElement(object NavigationHandle, Func<object, Element> RouteMap) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public NavigationTransition Transition { get; init; } = NavigationTransition.Default;
    public NavigationCacheMode CacheMode { get; init; } = NavigationCacheMode.Disabled;
    public int CacheSize { get; init; } = 10;
    internal object Route { get; } = ((INavigationHandle)NavigationHandle).CurrentRoute;
    public override IReadOnlyList<Element> Children => [RouteMap(Route)];
    private sealed class Surface : Border
    {
        internal TransformGroup? Slide;
        internal void StopSlide()
        {
            if (Slide is not { } group) return;
            Slide = null;
            if (ReferenceEquals(RenderTransform, group))
                SetCurrentValue(RenderTransformProperty, group.Children[0]);
            var offset = (TranslateTransform)group.Children[1];
            offset.BeginAnimation(TranslateTransform.XProperty, null);
            offset.BeginAnimation(TranslateTransform.YProperty, null);
        }
    }

    internal override FrameworkElement Create() => new Surface();
    internal override void Release(FrameworkElement control) => ((Surface)control).StopSlide();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (previous is not NavigationHostElement old || Equals(old.Route, Route)) return;
        var surface = (Surface)control;
        surface.StopSlide();
        var handle = (INavigationHandle)NavigationHandle;
        var transition = handle.PendingTransitionOverride ?? Transition;
        handle.PendingTransitionOverride = null;
        if (transition is SuppressTransition || !SystemParameters.ClientAreaAnimation) return;
        var slide = transition as Navigation.SlideTransition;
        var duration = slide?.Duration ?? (transition as FadeTransition)?.Duration ?? TimeSpan.FromMilliseconds(160);
        if (duration <= TimeSpan.Zero) return;
        if (slide is not null)
        {
            var offset = slide.Distance ?? 200;
            var horizontal = slide.Direction is SlideDirection.FromLeft or SlideDirection.FromRight;
            var start = slide.Direction is SlideDirection.FromLeft or SlideDirection.FromTop ? -offset : offset;
            var translate = new TranslateTransform();
            var original = control.RenderTransform;
            var group = new TransformGroup { Children = { original, translate } };
            surface.Slide = group;
            control.SetCurrentValue(UIElement.RenderTransformProperty, group);
            var move = new DoubleAnimation(start, 0, duration)
            {
                EasingFunction = slide.Easing, FillBehavior = FillBehavior.Stop
            };
            move.Completed += (_, _) =>
            {
                if (ReferenceEquals(surface.Slide, group)) surface.StopSlide();
            };
            translate.BeginAnimation(horizontal ? TranslateTransform.XProperty : TranslateTransform.YProperty, move);
        }
        control.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, (double)control.GetAnimationBaseValue(UIElement.OpacityProperty), duration)
            { EasingFunction = slide?.Easing, FillBehavior = FillBehavior.Stop });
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
