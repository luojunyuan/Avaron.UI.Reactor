using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Avaron.UI.Reactor.Core.V1Protocol;

namespace Avaron.UI.Reactor.Elements
{

/// <summary>Immutable resource overrides produced by <see cref="ResourceBuilder"/>.</summary>
public sealed record ResourceOverrides(
    IReadOnlyDictionary<string, object> Literals,
    IReadOnlyDictionary<string, ThemeRef> ThemeRefs)
{
    internal IEnumerable<string> AllKeys => Literals.Keys.Concat(ThemeRefs.Keys).Distinct(StringComparer.Ordinal);
}

/// <summary>
/// Builds per-control WPF resource overrides. Values are written to the native
/// <see cref="FrameworkElement.Resources"/> dictionary while the element is mounted.
/// </summary>
public sealed class ResourceBuilder
{
    private readonly Dictionary<string, object> _literals = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ThemeRef> _themeRefs = new(StringComparer.Ordinal);

    public ResourceBuilder Set(string key, string color)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(color);
        _literals[key] = ParseBrushOrString(color);
        _themeRefs.Remove(key);
        return this;
    }

    public ResourceBuilder Set(string key, Brush brush)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(brush);
        _literals[key] = brush;
        _themeRefs.Remove(key);
        return this;
    }

    public ResourceBuilder Set(string key, ThemeRef themeRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        _themeRefs[key] = themeRef;
        _literals.Remove(key);
        return this;
    }

    public ResourceBuilder Set(string key, double value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, float value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, int value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, long value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, bool value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, CornerRadius value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, Thickness value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, FontWeight value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, FontFamily value) => SetLiteral(key, value);
    public ResourceBuilder Set(string key, GridLength value) => SetLiteral(key, value);

    /// <summary>Stores an arbitrary WPF resource value.</summary>
    public ResourceBuilder Set(string key, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        _literals[key] = value;
        _themeRefs.Remove(key);
        return this;
    }

    /// <summary>Stores a literal color instead of converting it to a brush.</summary>
    public ResourceBuilder SetColor(string key, Color value) => SetLiteral(key, value);

    internal ResourceOverrides Build() => new(
        new Dictionary<string, object>(_literals, StringComparer.Ordinal),
        new Dictionary<string, ThemeRef>(_themeRefs, StringComparer.Ordinal));

    private ResourceBuilder SetLiteral(string key, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        _literals[key] = value;
        _themeRefs.Remove(key);
        return this;
    }

    private static object ParseBrushOrString(string value)
    {
        try
        {
            if (new BrushConverter().ConvertFromInvariantString(value) is Brush brush)
            {
                if (brush.CanFreeze) brush.Freeze();
                return brush;
            }
        }
        catch (FormatException)
        {
            // Resource keys are occasionally strings rather than colors.
        }
        catch (NotSupportedException)
        {
            // Keep an unrecognized value as a normal WPF resource.
        }

        return value;
    }
}

}

namespace Avaron.UI.Reactor.Accessibility
{

/// <summary>
/// A lightweight WPF decorator that exposes a composite element as one semantic
/// automation control. The child remains the normal Reactor visual tree.
/// </summary>
public sealed class SemanticPanel : Decorator
{
    public static readonly DependencyProperty SemanticRoleProperty =
        DependencyProperty.Register(nameof(SemanticRole), typeof(string), typeof(SemanticPanel));

    public static readonly DependencyProperty SemanticValueProperty =
        DependencyProperty.Register(nameof(SemanticValue), typeof(string), typeof(SemanticPanel));

    public static readonly DependencyProperty RangeMinimumProperty =
        DependencyProperty.Register(nameof(RangeMinimum), typeof(double), typeof(SemanticPanel), new PropertyMetadata(0d));

    public static readonly DependencyProperty RangeMaximumProperty =
        DependencyProperty.Register(nameof(RangeMaximum), typeof(double), typeof(SemanticPanel), new PropertyMetadata(0d));

    public static readonly DependencyProperty RangeValueProperty =
        DependencyProperty.Register(nameof(RangeValue), typeof(double), typeof(SemanticPanel), new PropertyMetadata(0d));

    public static readonly DependencyProperty IsReadOnlyProperty =
        DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(SemanticPanel), new PropertyMetadata(true));

    public string? SemanticRole
    {
        get => (string?)GetValue(SemanticRoleProperty);
        set => SetValue(SemanticRoleProperty, value);
    }

    public string? SemanticValue
    {
        get => (string?)GetValue(SemanticValueProperty);
        set => SetValue(SemanticValueProperty, value);
    }

    public double RangeMinimum
    {
        get => (double)GetValue(RangeMinimumProperty);
        set => SetValue(RangeMinimumProperty, value);
    }

    public double RangeMaximum
    {
        get => (double)GetValue(RangeMaximumProperty);
        set => SetValue(RangeMaximumProperty, value);
    }

    public double RangeValue
    {
        get => (double)GetValue(RangeValueProperty);
        set => SetValue(RangeValueProperty, value);
    }

    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SemanticPanelAutomationPeer(this);
}

/// <summary>Automation peer implementing value and range patterns for <see cref="SemanticPanel"/>.</summary>
public sealed class SemanticPanelAutomationPeer : FrameworkElementAutomationPeer, IRangeValueProvider, IValueProvider
{
    private SemanticPanel Panel => (SemanticPanel)Owner;

    public SemanticPanelAutomationPeer(SemanticPanel owner) : base(owner) { }

    protected override string GetClassNameCore() => nameof(SemanticPanel);

    protected override string GetLocalizedControlTypeCore() =>
        Panel.SemanticRole ?? Avaron.UI.Reactor.Localization.ReactorStrings.Get(
            Avaron.UI.Reactor.Localization.ReactorStringKeys.SemanticPanelControlType);

    protected override string GetNameCore() =>
        Panel.SemanticValue ?? Panel.SemanticRole ?? base.GetNameCore();

    protected override AutomationControlType GetAutomationControlTypeCore() =>
        Panel.SemanticRole?.ToLowerInvariant() switch
        {
            "slider" => AutomationControlType.Slider,
            "progressbar" or "progress" => AutomationControlType.ProgressBar,
            "spinbutton" or "spinner" => AutomationControlType.Spinner,
            "group" => AutomationControlType.Group,
            "list" => AutomationControlType.List,
            "listitem" => AutomationControlType.ListItem,
            "tab" => AutomationControlType.Tab,
            "tabitem" => AutomationControlType.TabItem,
            "tree" => AutomationControlType.Tree,
            "treeitem" => AutomationControlType.TreeItem,
            "menu" => AutomationControlType.Menu,
            "menuitem" => AutomationControlType.MenuItem,
            "toolbar" => AutomationControlType.ToolBar,
            "statusbar" => AutomationControlType.StatusBar,
            "image" => AutomationControlType.Image,
            "document" => AutomationControlType.Document,
            "custom" => AutomationControlType.Custom,
            _ => AutomationControlType.Group,
        };

    public override object? GetPattern(PatternInterface patternInterface)
    {
        if (patternInterface == PatternInterface.RangeValue && Panel.RangeMaximum != Panel.RangeMinimum)
            return this;
        if (patternInterface == PatternInterface.Value && Panel.SemanticValue is not null)
            return this;
        return base.GetPattern(patternInterface);
    }

    double IRangeValueProvider.Minimum => Panel.RangeMinimum;
    double IRangeValueProvider.Maximum => Panel.RangeMaximum;
    double IRangeValueProvider.Value => Panel.RangeValue;
    double IRangeValueProvider.SmallChange => 1;
    double IRangeValueProvider.LargeChange => (Panel.RangeMaximum - Panel.RangeMinimum) / 10d;
    bool IRangeValueProvider.IsReadOnly => Panel.IsReadOnly;

    void IRangeValueProvider.SetValue(double value)
    {
        if (!Panel.IsReadOnly)
            Panel.RangeValue = value;
    }

    string IValueProvider.Value => Panel.SemanticValue ?? string.Empty;
    bool IValueProvider.IsReadOnly => Panel.IsReadOnly;

    void IValueProvider.SetValue(string value)
    {
        if (!Panel.IsReadOnly)
            Panel.SemanticValue = value;
    }
}

}

namespace Avaron.UI.Reactor.Input
{

/// <summary>Directional focus navigation mode used by the XYFocus modifiers.</summary>
public enum XYFocusKeyboardNavigationMode
{
    Auto,
    Enabled,
    Disabled,
}

}

namespace Avaron.UI.Reactor
{

using Avaron.UI.Reactor.Accessibility;
using Avaron.UI.Reactor.Elements;
using Avaron.UI.Reactor.Input;

/// <summary>Semantic values accepted by <see cref="ElementExtensions.Semantics{T}"/>.</summary>
public sealed record SemanticDescription(
    string? Role = null,
    string? Value = null,
    double? RangeMin = null,
    double? RangeMax = null,
    double? RangeValue = null,
    bool IsReadOnly = true);

/// <summary>Element wrapper that exposes a composite child as one automation control.</summary>
public sealed record SemanticElement(Element Child, SemanticDescription Semantics) : WpfElement
{
    public override IReadOnlyList<Element> Children => [Child];

    internal override FrameworkElement Create() => new SemanticPanel();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is not SemanticPanel panel)
            return;
        panel.SemanticRole = Semantics.Role;
        panel.SemanticValue = Semantics.Value;
        panel.RangeMinimum = Semantics.RangeMin ?? 0d;
        panel.RangeMaximum = Semantics.RangeMax ?? 0d;
        panel.RangeValue = Semantics.RangeValue ?? 0d;
        panel.IsReadOnly = Semantics.IsReadOnly;
    }
}

/// <summary>Element modifier state for a rich tooltip.</summary>
internal sealed class RichToolTipState
{
    public ToolTip? ToolTip;
    public Element? Description;
}

/// <summary>Applies resource, tooltip, and directional focus modifiers to WPF controls.</summary>
public static partial class ElementExtensions
{
    private const int ToolTipPlacementTargetReferenceSlot = 200_020;
    private const int XyFocusUpReferenceSlot = 200_010;
    private const int XyFocusDownReferenceSlot = 200_011;
    private const int XyFocusLeftReferenceSlot = 200_012;
    private const int XyFocusRightReferenceSlot = 200_013;

    private static readonly ConditionalWeakTable<FrameworkElement, ResourceState> ResourceStates = new();
    private static readonly ConditionalWeakTable<FrameworkElement, RichToolTipState> ToolTipStates = new();

    /// <summary>Wraps the element in a semantic automation description.</summary>
    public static SemanticElement Semantics<T>(this T element,
        string? role = null,
        string? value = null,
        double? rangeMin = null,
        double? rangeMax = null,
        double? rangeValue = null,
        bool isReadOnly = true) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        return new SemanticElement(element,
            new SemanticDescription(role, value, rangeMin, rangeMax, rangeValue, isReadOnly));
    }

    /// <summary>Sets an element resource override using the fluent resource builder.</summary>
    public static T Resources<T>(this T element, Action<ResourceBuilder> configure) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new ResourceBuilder();
        configure(builder);
        return element with { ResourceOverrides = builder.Build() };
    }

    /// <summary>Attaches an element-backed rich WPF tooltip.</summary>
    public static T WithToolTip<T>(this T element, Element tooltip) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(tooltip);
        return element with { Modifiers = element.Modifiers with { RichToolTip = tooltip, ToolTip = null } };
    }

    /// <summary>Attaches an element-backed tooltip and controls its placement.</summary>
    public static T WithToolTip<T>(this T element, Element tooltip, PlacementMode placement) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(tooltip);
        return element with { Modifiers = element.Modifiers with { RichToolTip = tooltip, ToolTip = null, ToolTipPlacement = placement } };
    }

    /// <summary>Positions a tooltip relative to another mounted element.</summary>
    public static T ToolTipPlacementTarget<T>(this T element, ElementRef target) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(target);
        return element with { ToolTipPlacementTargetRef = target };
    }

    private static Element BindToolTipTarget(Element element, ElementRef target)
    {
        return element with
        {
            Configure = element.Configure + (control => ReferenceEdgeWiring.WireReferenceEdge(
                control,
                ToolTipPlacementTargetReferenceSlot,
                target,
                static (control, current) =>
                {
                    if (current is not null)
                        ToolTipService.SetPlacementTarget(control, current);
                    else
                        control.ClearValue(ToolTipService.PlacementTargetProperty);
                })),
            OnRemoved = element.OnRemoved.SetItem(
                ToolTipPlacementTargetReferenceSlot,
                control => ReferenceEdgeWiring.ClearReferenceEdge(control, ToolTipPlacementTargetReferenceSlot)),
        };
    }

    /// <summary>Typed reference overload for tooltip placement.</summary>
    public static T ToolTipPlacementTarget<T>(this T element, ElementRef<FrameworkElement> target) where T : Element =>
        element.ToolTipPlacementTarget((ElementRef)target);

    /// <summary>Reference overload used by the WPF <c>UseElementRef</c> hook.</summary>
    public static T ToolTipPlacementTarget<T>(this T element, Ref<FrameworkElement?> target) where T : Element
    {
        ArgumentNullException.ThrowIfNull(target);
        return element with
        {
            Configure = element.Configure + (control => ApplyPlacementTarget(control, target)),
            OnRemoved = element.OnRemoved.SetItem(ToolTipService.PlacementTargetProperty, control => ClearPlacementTarget(control, target)),
        };
    }

    /// <summary>Enables or disables directional keyboard/gamepad focus navigation.</summary>
    public static T XYFocusKeyboardNavigation<T>(this T element, XYFocusKeyboardNavigationMode mode) where T : Element =>
        element with { Modifiers = element.Modifiers with { XYFocusKeyboardNavigation = mode } };

    private static Element BindFocusNavigation(Element element, XYFocusKeyboardNavigationMode mode) =>
        element with
        {
            Configure = element.Configure + (control => XYFocus.SetKeyboardNavigation(control, mode)),
            OnRemoved = element.OnRemoved.SetItem(XYFocus.KeyboardNavigationProperty, XYFocus.ClearKeyboardNavigation),
        };

    /// <summary>Sets the directional focus target above this element.</summary>
    public static T XYFocusUp<T>(this T element, ElementRef target) where T : Element =>
        element with { XYFocusUpRef = target ?? throw new ArgumentNullException(nameof(target)) };

    public static T XYFocusDown<T>(this T element, ElementRef target) where T : Element =>
        element with { XYFocusDownRef = target ?? throw new ArgumentNullException(nameof(target)) };

    public static T XYFocusLeft<T>(this T element, ElementRef target) where T : Element =>
        element with { XYFocusLeftRef = target ?? throw new ArgumentNullException(nameof(target)) };

    public static T XYFocusRight<T>(this T element, ElementRef target) where T : Element =>
        element with { XYFocusRightRef = target ?? throw new ArgumentNullException(nameof(target)) };

    private static T SetXYFocus<T>(T element, ElementRef target,
        Action<FrameworkElement, FrameworkElement?> set, Action<FrameworkElement> clear,
        int slot) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(target);
        return element with
        {
            Configure = element.Configure + (control => ReferenceEdgeWiring.WireReferenceEdge(
                control,
                slot,
                target,
                (native, current) =>
                {
                    if (current is null) clear(native);
                    else set(native, current);
                })),
            OnRemoved = element.OnRemoved.SetItem(
                slot,
                control => ReferenceEdgeWiring.ClearReferenceEdge(control, slot)),
        };
    }

    internal static void ApplyResources(FrameworkElement control, ResourceOverrides overrides, ElementTheme themeMode = ElementTheme.Default)
    {
        var state = ResourceStates.GetOrCreateValue(control);
        var desired = overrides.AllKeys.ToHashSet(StringComparer.Ordinal);
        foreach (var key in state.Values.Keys.Where(key => !desired.Contains(key)).ToArray())
        {
            RemoveOwnedResource(control, key, state);
        }

        foreach (var (key, value) in overrides.Literals)
        {
            control.Resources[key] = value;
            state.Values[key] = value;
        }

        foreach (var (key, theme) in overrides.ThemeRefs)
        {
            var value = theme.Resolve(control, themeMode);
            if (value is null)
                control.Resources.Remove(key);
            else
                control.Resources[key] = value;
            state.Values[key] = value;
        }
    }

    internal static void ClearResources(FrameworkElement control)
    {
        if (!ResourceStates.TryGetValue(control, out var state))
            return;
        foreach (var key in state.Values.Keys.ToArray())
            RemoveOwnedResource(control, key, state);
        ResourceStates.Remove(control);
    }

    private static void RemoveOwnedResource(FrameworkElement control, string key, ResourceState state)
    {
        if (state.Values.TryGetValue(key, out var value) &&
            (!control.Resources.Contains(key) || Equals(control.Resources[key], value)))
            control.Resources.Remove(key);
        state.Values.Remove(key);
    }

    private static void ApplyToolTip(FrameworkElement control, Element description, PlacementMode? placement)
    {
        var state = ToolTipStates.GetOrCreateValue(control);
        if (state.ToolTip is not null && Equals(state.Description, description))
        {
            if (placement is { } unchangedPlacement)
                ToolTipService.SetPlacement(control, unchangedPlacement);
            return;
        }

        if (state.ToolTip is not null)
            ToolTipService.SetToolTip(control, null);
        var content = new ReactorHost();
        try { content.Mount(_ => description); }
        catch { content.Dispose(); throw; }
        (state.ToolTip?.Content as ReactorHost)?.Dispose();
        var tooltip = new ToolTip { Content = content };
        ToolTipService.SetToolTip(control, tooltip);
        if (placement is { } requestedPlacement)
            ToolTipService.SetPlacement(control, requestedPlacement);
        state.ToolTip = tooltip;
        state.Description = description;
    }

    private static void ClearToolTip(FrameworkElement control)
    {
        if (!ToolTipStates.TryGetValue(control, out var state))
            return;
        if (ReferenceEquals(ToolTipService.GetToolTip(control), state.ToolTip))
            ToolTipService.SetToolTip(control, null);
        control.ClearValue(ToolTipService.PlacementProperty);
        (state.ToolTip?.Content as ReactorHost)?.Dispose();
        ToolTipStates.Remove(control);
    }

    private static void ApplyPlacementTarget(FrameworkElement control, ElementRef target)
    {
        ToolTipService.SetPlacementTarget(control, target.Current);
    }

    private static void ApplyPlacementTarget(FrameworkElement control, Ref<FrameworkElement?> target)
    {
        ToolTipService.SetPlacementTarget(control, target.Current);
    }

    private static void ClearPlacementTarget(FrameworkElement control, ElementRef target)
    {
        if (ReferenceEquals(ToolTipService.GetPlacementTarget(control), target.Current) || target.Current is null)
            control.ClearValue(ToolTipService.PlacementTargetProperty);
    }

    private static void ClearPlacementTarget(FrameworkElement control, Ref<FrameworkElement?> target)
    {
        if (ReferenceEquals(ToolTipService.GetPlacementTarget(control), target.Current) || target.Current is null)
            control.ClearValue(ToolTipService.PlacementTargetProperty);
    }

    private sealed class ResourceState
    {
        public Dictionary<string, object?> Values { get; } = new(StringComparer.Ordinal);
    }
}

/// <summary>WPF attached values used by the XYFocus modifiers.</summary>
public static class XYFocus
{
    public static readonly DependencyProperty KeyboardNavigationProperty =
        DependencyProperty.RegisterAttached("KeyboardNavigation", typeof(XYFocusKeyboardNavigationMode), typeof(XYFocus),
            new FrameworkPropertyMetadata(XYFocusKeyboardNavigationMode.Auto));

    public static readonly DependencyProperty UpProperty =
        DependencyProperty.RegisterAttached("Up", typeof(FrameworkElement), typeof(XYFocus));
    public static readonly DependencyProperty DownProperty =
        DependencyProperty.RegisterAttached("Down", typeof(FrameworkElement), typeof(XYFocus));
    public static readonly DependencyProperty LeftProperty =
        DependencyProperty.RegisterAttached("Left", typeof(FrameworkElement), typeof(XYFocus));
    public static readonly DependencyProperty RightProperty =
        DependencyProperty.RegisterAttached("Right", typeof(FrameworkElement), typeof(XYFocus));

    public static void SetKeyboardNavigation(DependencyObject element, XYFocusKeyboardNavigationMode value) =>
        element.SetValue(KeyboardNavigationProperty, value);
    public static XYFocusKeyboardNavigationMode GetKeyboardNavigation(DependencyObject element) =>
        (XYFocusKeyboardNavigationMode)element.GetValue(KeyboardNavigationProperty);
    public static void ClearKeyboardNavigation(DependencyObject element) => element.ClearValue(KeyboardNavigationProperty);

    public static void SetUp(DependencyObject element, FrameworkElement? target) => element.SetValue(UpProperty, target);
    public static FrameworkElement? GetUp(DependencyObject element) => (FrameworkElement?)element.GetValue(UpProperty);
    public static void ClearUp(DependencyObject element) => element.ClearValue(UpProperty);
    public static void SetDown(DependencyObject element, FrameworkElement? target) => element.SetValue(DownProperty, target);
    public static FrameworkElement? GetDown(DependencyObject element) => (FrameworkElement?)element.GetValue(DownProperty);
    public static void ClearDown(DependencyObject element) => element.ClearValue(DownProperty);
    public static void SetLeft(DependencyObject element, FrameworkElement? target) => element.SetValue(LeftProperty, target);
    public static FrameworkElement? GetLeft(DependencyObject element) => (FrameworkElement?)element.GetValue(LeftProperty);
    public static void ClearLeft(DependencyObject element) => element.ClearValue(LeftProperty);
    public static void SetRight(DependencyObject element, FrameworkElement? target) => element.SetValue(RightProperty, target);
    public static FrameworkElement? GetRight(DependencyObject element) => (FrameworkElement?)element.GetValue(RightProperty);
    public static void ClearRight(DependencyObject element) => element.ClearValue(RightProperty);
}

}
