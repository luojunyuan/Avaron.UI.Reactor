namespace Avaron.UI.Reactor.Hooks;

/// <summary>Component extension for stable deferred WPF focus.</summary>
public static class UseElementFocusExtensions
{
    public static (global::Avaron.UI.Reactor.ElementRef Ref, Action RequestFocus)
        UseElementFocus(this global::Avaron.UI.Reactor.Component component,
            global::Avaron.UI.Reactor.FocusState state = global::Avaron.UI.Reactor.FocusState.Programmatic) =>
        component.HookContext.UseElementFocus(state);
}
