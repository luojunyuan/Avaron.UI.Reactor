namespace Avaron.UI.Reactor;

public sealed partial class RenderContext
{
    /// <summary>Reads the nearest validation context or creates a component-local one.</summary>
    public ValidationContext UseValidationContext() =>
        ValidationContextHookExtensions.UseValidationContext(this);

    /// <summary>Creates an independent child validation context.</summary>
    public (ValidationContext Child, ValidationContext? Parent) UseChildValidationContext() =>
        ValidationContextHookExtensions.UseChildValidationContext(this);

    /// <summary>Returns the stable focus manager for this render context.</summary>
    public Hooks.FocusManager UseFocus() => UseFocusExtensions.UseFocus(this);

    /// <summary>Returns the live region announcer for this render context.</summary>
    public AnnounceHandle UseAnnounce() => UseAnnounceExtensions.UseAnnounce(this);
}

public abstract partial class Component
{
    /// <summary>Reads the nearest validation context or creates a component-local one.</summary>
    public ValidationContext UseValidationContext() =>
        ValidationContextHookExtensions.UseValidationContext(HookContext);

    /// <summary>Creates an independent child validation context.</summary>
    public (ValidationContext Child, ValidationContext? Parent) UseChildValidationContext() =>
        ValidationContextHookExtensions.UseChildValidationContext(HookContext);

    /// <summary>Returns the stable focus manager for this component.</summary>
    public Hooks.FocusManager UseFocus() => HookContext.UseFocus();

    /// <summary>Returns the live region announcer for this component.</summary>
    public AnnounceHandle UseAnnounce() => HookContext.UseAnnounce();
}
