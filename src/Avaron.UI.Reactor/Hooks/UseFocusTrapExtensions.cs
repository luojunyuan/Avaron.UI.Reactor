namespace Avaron.UI.Reactor.Hooks;

/// <summary>Component extension for a stable WPF focus trap handle.</summary>
public static class UseFocusTrapExtensions
{
    public static FocusTrapHandle UseFocusTrap(
        this global::Avaron.UI.Reactor.Component component, bool isActive)
    {
        ArgumentNullException.ThrowIfNull(component);
        var handle = component.HookContext.UseRef<FocusTrapHandle?>();
        handle.Current ??= new FocusTrapHandle();
        handle.Current.IsActive = isActive;
        return handle.Current;
    }
}
