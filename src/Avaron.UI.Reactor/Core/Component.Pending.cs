using System.Windows;
using System.Windows.Controls;

namespace Avaron.UI.Reactor;

public abstract partial class Component
{
    /// <summary>
    /// Renders <paramref name="fallback"/> while resources requested by
    /// <paramref name="renderContent"/> are in their initial loading state.
    /// The content callback runs on every render, so hooks inside it must keep a stable order.
    /// </summary>
    /// <remarks>
    /// Both branches remain mounted and visibility switches between them. This keeps the
    /// content's hook slots and WPF state alive while the fallback is visible. Nested calls
    /// create independent pending scopes.
    /// </remarks>
    protected Element Pending(Func<Element> renderContent, Element fallback)
    {
        ArgumentNullException.ThrowIfNull(renderContent);
        ArgumentNullException.ThrowIfNull(fallback);

        var scopeRef = Hooks.UseRef<Hooks.PendingScope?>(null);
        scopeRef.Current ??= new Hooks.PendingScope();
        var scope = scopeRef.Current;
        var (_, tick) = Hooks.UseReducer(0, threadSafe: true);

        Hooks.UseEffect(() =>
        {
            Action handler = () => tick(value => value + 1);
            scope.Changed += handler;
            return () => scope.Changed -= handler;
        });

        Element content;
        using (Hooks.PushContext(AppContexts.PendingScope, scope))
        {
            content = renderContent();
        }

        bool showFallback = scope.AnyLoading;
        var star = new GridLength(1, GridUnitType.Star);
        return Factories.Grid([star], [star], content.IsVisible(!showFallback), fallback.IsVisible(showFallback));
    }
}
