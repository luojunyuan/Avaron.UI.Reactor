using System.Windows.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Avaron.UI.Reactor.Animation;

namespace Avaron.UI.Reactor;

// WPF has no direct equivalents for a handful of WinUI descriptor values.
// Keeping small immutable values in the DSL lets applications retain the
// preview.19 source shape while the WPF renderer stores or maps the values to
// attached properties where possible.
public enum ElementTheme
{
    Default,
    Light,
    Dark,
}

public enum AccessibilityView
{
    Raw,
    Control,
    Content,
}

public enum AutomationLandmarkType
{
    None,
    Main,
    Navigation,
    Search,
    Form,
    Custom,
}

public enum BackdropKind
{
    None,
    Mica,
    MicaAlt,
    DesktopAcrylic,
    AcrylicThin,
    Transparent,
    Acrylic = AcrylicThin,
    HostBackdrop = MicaAlt,
}

public enum ElementSoundMode
{
    Default,
    FocusOnly,
    Off,
}

public enum PasswordRevealMode
{
    Peek,
    Hidden,
}

public enum OpticalMarginAlignment
{
    None,
    TrimSideBearings,
}

public enum TextLineBounds
{
    Full,
    TrimToCapHeight,
    TrimToBaseline,
    TrimToBaselineThenCapHeight,
}

public enum TextReadingOrder
{
    Default,
    UseFlowDirection,
    DetectFromContent,
}

/// <summary>WPF storage form for WinUI's transition collection.</summary>
public sealed class TransitionCollection : List<Transition>
{
    public TransitionCollection() { }
    public TransitionCollection(IEnumerable<Transition> transitions) : base(transitions) { }
}

/// <summary>Minimal formatter contract used by NumberBox on WPF.</summary>
public interface INumberFormatter2
{
    string Format(double value);
}

/// <summary>Marker base for platform backdrop factories.</summary>
public abstract class SystemBackdrop { }

public sealed record BackdropChoice(BackdropKind? Kind, Func<SystemBackdrop>? Factory)
{
    public static BackdropChoice Of(BackdropKind kind) => new(kind, null);
    public static BackdropChoice Of(Func<SystemBackdrop> factory) =>
        new(null, factory ?? throw new ArgumentNullException(nameof(factory)));
}

/// <summary>Declarative layout animation settings used by the WPF renderer.</summary>
public sealed record LayoutAnimationConfig
{
    public TimeSpan Duration { get; init; } = TimeSpan.FromMilliseconds(300);
    public bool UseSpring { get; init; }
    public float DampingRatio { get; init; } = 0.6f;
    public float Period { get; init; } = 0.08f;
    public bool AnimateOffset { get; init; } = true;
    public bool AnimateSize { get; init; } = true;
}

/// <summary>WPF approximation of WinUI's ItemsRepeater surface.</summary>
public class ItemsRepeater : ListBox
{
    /// <summary>
    /// WPF has no WinUI <c>Layout</c> object.  The port retains the caller's
    /// layout descriptor so a host can inspect and apply it when configuring
    /// an items panel; no platform type is fabricated here.
    /// </summary>
    public object? Layout { get; set; }

    /// <summary>The typed row factory currently installed on this repeater.</summary>
    public IElementFactory? ElementFactory { get; internal set; }

    /// <summary>Installs a factory without replacing existing realized rows.</summary>
    public void SetElementFactory(IElementFactory? factory) => ElementFactory = factory;

    /// <summary>Realizes one row through the installed WPF factory.</summary>
    public UIElement? Realize(object? data)
    {
        if (ElementFactory is null) return null;
        var element = ElementFactory.GetElement(new ElementFactoryGetArgs { Data = data, Parent = this });
        if (!Items.Contains(element)) Items.Add(element);
        return element;
    }

    /// <summary>Returns a realized row to the installed factory's recycle queue.</summary>
    public void Recycle(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        ElementFactory?.RecycleElement(new ElementFactoryRecycleArgs { Element = element, Parent = this });
        if (Items.Contains(element)) Items.Remove(element);
    }

    /// <summary>Reconciles all rows currently realized by the installed factory.</summary>
    public void RefreshRealizedItems()
    {
        if (ElementFactory is ElementFactory<object> factory)
            factory.RefreshRealizedItems(this);
        else if (ElementFactory is not null)
        {
            var method = ElementFactory.GetType().GetMethod(nameof(ElementFactory<object>.RefreshRealizedItems),
                [typeof(ItemsRepeater)]);
            method?.Invoke(ElementFactory, [this]);
        }
    }
}

/// <summary>Attached semantic data retained when WPF has no matching property.</summary>
public sealed record AccessibilityModifiers
{
    public string? FullDescription { get; init; }
    public AutomationLandmarkType? LandmarkType { get; init; }
    public AccessibilityView? AccessibilityView { get; init; }
    public int? Level { get; init; }
    public string? LabeledBy { get; init; }
    public ElementRef? LabeledByRef { get; init; }
    public IReadOnlyList<ElementRef>? DescribedByRefs { get; init; }
    public IReadOnlyList<ElementRef>? FlowsToRefs { get; init; }
    public IReadOnlyList<ElementRef>? FlowsFromRefs { get; init; }
    public AutomationLiveSetting? LiveSetting { get; init; }
    public KeyboardNavigationMode? TabFocusNavigation { get; init; }
    public bool? IsRequiredForForm { get; init; }
    public int? PositionInSet { get; init; }
    public int? SizeOfSet { get; init; }
    public string? HelpText { get; init; }
    public string? ItemStatus { get; init; }

    /// <summary>Merges non-null values from <paramref name="other"/> over this bucket.</summary>
    public AccessibilityModifiers Merge(AccessibilityModifiers other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return this with
        {
            FullDescription = other.FullDescription ?? FullDescription,
            LandmarkType = other.LandmarkType ?? LandmarkType,
            AccessibilityView = other.AccessibilityView ?? AccessibilityView,
            Level = other.Level ?? Level,
            LabeledBy = other.LabeledBy ?? LabeledBy,
            LabeledByRef = other.LabeledByRef ?? LabeledByRef,
            DescribedByRefs = other.DescribedByRefs ?? DescribedByRefs,
            FlowsToRefs = other.FlowsToRefs ?? FlowsToRefs,
            FlowsFromRefs = other.FlowsFromRefs ?? FlowsFromRefs,
            LiveSetting = other.LiveSetting ?? LiveSetting,
            TabFocusNavigation = other.TabFocusNavigation ?? TabFocusNavigation,
            IsRequiredForForm = other.IsRequiredForForm ?? IsRequiredForForm,
            PositionInSet = other.PositionInSet ?? PositionInSet,
            SizeOfSet = other.SizeOfSet ?? SizeOfSet,
            HelpText = other.HelpText ?? HelpText,
            ItemStatus = other.ItemStatus ?? ItemStatus,
        };
    }
}

/// <summary>Portable event argument shims for modifier callbacks whose WinUI
/// event types do not exist on WPF.</summary>
public sealed class PointerRoutedEventArgs(EventArgs original) : EventArgs
{
    public EventArgs Original { get; } = original;
}

public sealed class HoldingRoutedEventArgs(EventArgs original) : EventArgs
{
    public EventArgs Original { get; } = original;
}

public sealed class CharacterReceivedRoutedEventArgs(string text) : EventArgs
{
    public string Text { get; } = text;
}

public sealed class AccessKeyDisplayRequestedEventArgs(EventArgs original) : EventArgs
{
    public EventArgs Original { get; } = original;
}
