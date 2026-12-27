namespace Avaron.UI.Reactor.Hooks;

/// <summary>Props for <see cref="PendingComponent"/>.</summary>
public sealed record PendingProps(Element Fallback, Element Child);

/// <summary>Factory for a pending boundary that keeps its child subtree mounted.</summary>
public static class PendingFactory
{
    /// <summary>
    /// Shows <paramref name="fallback"/> while a resource below
    /// <paramref name="child"/> is in its initial loading state. The child remains
    /// mounted and is made visible again when loading completes.
    /// </summary>
    public static Element Pending(Element fallback, Element child)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        ArgumentNullException.ThrowIfNull(child);
        return Factories.Component<PendingComponent, PendingProps>(new(fallback, child));
    }
}

/// <summary>Component backing <see cref="PendingFactory.Pending"/>.</summary>
public sealed class PendingComponent : Component<PendingProps>
{
    public override Element Render()
    {
        var scopeRef = UseRef<PendingScope?>();
        scopeRef.Current ??= new PendingScope();
        var scope = scopeRef.Current!;
        var (_, tick) = UseReducer(0, threadSafe: true);

        UseEffect(() =>
        {
            Action changed = () => tick(value => value + 1);
            scope.Changed += changed;
            return () => scope.Changed -= changed;
        });

        var showFallback = scope.AnyLoading;
        return Factories.Grid(
                [new System.Windows.GridLength(1, System.Windows.GridUnitType.Star)],
                [new System.Windows.GridLength(1, System.Windows.GridUnitType.Star)],
                Props.Child.IsVisible(!showFallback),
                Props.Fallback.IsVisible(showFallback))
            .Provide(AppContexts.PendingScope, scope);
    }

    // Parent renders can replace either prop while the component instance is retained.
    protected internal override bool ShouldUpdate() => true;
}
