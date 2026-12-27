namespace Avaron.UI.Reactor.Hooks;

/// <summary>
/// Extension surface retained for source compatibility with preview.19. The
/// concrete implementation is an instance hook on <see cref="RenderContext"/>
/// so calls from either form share the same hook slots.
/// </summary>
public static class UseMemoCellsExtensions
{
    public static Element[] UseMemoCells<T>(
        this RenderContext context,
        IReadOnlyList<T> items,
        Func<T, int, Element> builder,
        params object[] dependencies)
        where T : notnull => context.UseMemoCells(items, builder, dependencies);

    public static Element[] UseMemoCellsByKey<T, TKey>(
        this RenderContext context,
        IReadOnlyList<T> items,
        Func<T, TKey> keySelector,
        Func<T, int, Element> builder,
        params object[] dependencies)
        where T : notnull
        where TKey : notnull => context.UseMemoCellsByKey(items, keySelector, builder, dependencies);

    public static Element[] UseMemoCellsByIndex<T>(
        this RenderContext context,
        IReadOnlyList<T> items,
        IReadOnlyList<int> changedIndices,
        Func<T, int, Element> builder,
        params object[] dependencies)
        where T : notnull => context.UseMemoCellsByIndex(items, changedIndices, builder, dependencies);
}

/// <summary>Component receiver shims from the upstream API.</summary>
public static class ComponentUseMemoCellsExtensions
{
    public static Element[] UseMemoCells<T>(
        this Component component,
        IReadOnlyList<T> items,
        Func<T, int, Element> builder,
        params object[] dependencies)
        where T : notnull => component.HookContext.UseMemoCells(items, builder, dependencies);

    public static Element[] UseMemoCellsByKey<T, TKey>(
        this Component component,
        IReadOnlyList<T> items,
        Func<T, TKey> keySelector,
        Func<T, int, Element> builder,
        params object[] dependencies)
        where T : notnull
        where TKey : notnull => component.HookContext.UseMemoCellsByKey(items, keySelector, builder, dependencies);

    public static Element[] UseMemoCellsByIndex<T>(
        this Component component,
        IReadOnlyList<T> items,
        IReadOnlyList<int> changedIndices,
        Func<T, int, Element> builder,
        params object[] dependencies)
        where T : notnull => component.HookContext.UseMemoCellsByIndex(items, changedIndices, builder, dependencies);
}
