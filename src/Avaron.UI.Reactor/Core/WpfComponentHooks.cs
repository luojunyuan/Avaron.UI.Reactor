using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace Avaron.UI.Reactor;

public abstract partial class Component
{
    /// <summary>Creates a stable reference that a generated WPF factory can attach to a native element.</summary>
    protected Ref<FrameworkElement?> UseElementRef() => UseRef<FrameworkElement?>(null);

    /// <summary>Requests keyboard focus after commit and when <paramref name="shouldFocus"/> changes.</summary>
    protected void UseFocus(
        Ref<FrameworkElement?> elementRef,
        bool shouldFocus,
        params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(elementRef);
        UseEffect(() =>
        {
            if (!shouldFocus || elementRef.Current is not { } element)
            {
                return null;
            }

            if (element.IsLoaded)
            {
                _ = element.Focus();
                return null;
            }

            RoutedEventHandler onLoaded = null!;
            onLoaded = (_, _) =>
            {
                element.Loaded -= onLoaded;
                _ = element.Focus();
            };
            element.Loaded += onLoaded;
            return () => element.Loaded -= onLoaded;
        }, WithDependencies(elementRef, shouldFocus, dependencies));
    }

    /// <summary>Raises a WPF live-region announcement when the message or its dependencies change.</summary>
    protected void UseAnnounce(
        Ref<FrameworkElement?> elementRef,
        string message,
        AutomationLiveSetting liveSetting = AutomationLiveSetting.Polite,
        params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(elementRef);
        ArgumentNullException.ThrowIfNull(message);
        UseEffect(() =>
        {
            var element = elementRef.Current;
            if (element is null || message.Length == 0)
            {
                return;
            }

            AutomationProperties.SetLiveSetting(element, liveSetting);
            var peer = UIElementAutomationPeer.CreatePeerForElement(element);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }, WithDependencies(elementRef, message, liveSetting, dependencies));
    }

    /// <summary>Creates a stable focus trap handle for a modal or flyout subtree.</summary>
    protected Hooks.FocusTrapHandle UseFocusTrap(bool isActive)
    {
        var handleRef = UseRef<Hooks.FocusTrapHandle?>(null);
        handleRef.Current ??= new Hooks.FocusTrapHandle();
        handleRef.Current.IsActive = isActive;
        return handleRef.Current;
    }

    private static object?[] WithDependencies(
        object first,
        object? second,
        object?[] dependencies) =>
        WithDependencies(first, second, null, dependencies);

    private static object?[] WithDependencies(
        object first,
        object? second,
        object? third,
        object?[] dependencies)
    {
        var result = new object?[dependencies.Length + (third is null ? 2 : 3)];
        result[0] = first;
        result[1] = second;
        if (third is not null)
        {
            result[2] = third;
        }

        Array.Copy(dependencies, 0, result, third is null ? 2 : 3, dependencies.Length);
        return result;
    }
}
