using System.Windows.Input;

namespace Avaron.UI.Reactor.Input;

/// <summary>Imperative focus operations for a mounted WPF element reference.</summary>
public static class FocusManager
{
    /// <summary>Moves keyboard focus to <paramref name="target"/> when it is mounted.</summary>
    public static bool Focus(global::Avaron.UI.Reactor.ElementRef target,
        global::Avaron.UI.Reactor.FocusState state = global::Avaron.UI.Reactor.FocusState.Programmatic)
    {
        if (target?.Current is not { } element) return false;
        if (state == global::Avaron.UI.Reactor.FocusState.Unfocused)
        {
            Keyboard.ClearFocus();
            return Keyboard.FocusedElement is null;
        }

        return element.Focus();
    }

    /// <summary>
    /// Moves focus on the target dispatcher and reports whether WPF accepted the
    /// request. A target that was unmounted before dispatch is ignored.
    /// </summary>
    public static async Task<bool> FocusAsync(global::Avaron.UI.Reactor.ElementRef target,
        global::Avaron.UI.Reactor.FocusState state = global::Avaron.UI.Reactor.FocusState.Programmatic)
    {
        if (target?.Current is not { } element) return false;
        if (element.Dispatcher.CheckAccess())
            return Focus(target, state);

        return await element.Dispatcher.InvokeAsync(
            () => ReferenceEquals(target.Current, element) && Focus(target, state));
    }
}
