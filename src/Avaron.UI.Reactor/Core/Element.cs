using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Avaron.UI.Reactor.Hooks;

namespace Avaron.UI.Reactor;

/// <summary>
/// Immutable description of a WPF visual. Elements are created by the DSL and
/// translated into native controls by <see cref="ReactorHost"/>.
/// </summary>
public abstract partial record Element
{
    /// <summary>Optional stable identity used when reconciling a list of children.</summary>
    public string? Key { get; init; }

    /// <summary>Source call site recorded by generated factories for diagnostics and tooling.</summary>
    public Diagnostics.SourceLocation? Source { get; init; }

    /// <summary>Optional reference that receives this element's mounted native WPF control.</summary>
    public Ref<FrameworkElement?>? FrameworkElementRef { get; init; }

    /// <summary>Properties shared by all WPF elements.</summary>
    public ElementModifiers Modifiers { get; init; } = new();

    /// <summary>Grid position for this element when it is a child of a Grid.</summary>
    public int GridRow { get; init; }

    /// <summary>Grid position for this element when it is a child of a Grid.</summary>
    public int GridColumn { get; init; }

    /// <summary>Number of grid rows occupied by this element.</summary>
    public int RowSpan { get; init; } = 1;

    /// <summary>Number of grid columns occupied by this element.</summary>
    public int ColumnSpan { get; init; } = 1;

    /// <summary>Optional Canvas.Left attached value when this element is in a Canvas.</summary>
    public double? CanvasLeft { get; init; }

    /// <summary>Optional Canvas.Top attached value when this element is in a Canvas.</summary>
    public double? CanvasTop { get; init; }

    /// <summary>Child elements rendered inside this element.</summary>
    public virtual IReadOnlyList<Element> Children => Array.Empty<Element>();
}

/// <summary>Layout properties shared by all element records.</summary>
public sealed record ElementModifiers
{
    public Thickness? Margin { get; init; }
    public double? Width { get; init; }
    public double? Height { get; init; }
    public double? MinWidth { get; init; }
    public double? MinHeight { get; init; }
    public double? MaxWidth { get; init; }
    public double? MaxHeight { get; init; }
    public HorizontalAlignment? HorizontalAlignment { get; init; }
    public VerticalAlignment? VerticalAlignment { get; init; }
    public Visibility? Visibility { get; init; }
    public FocusTrapHandle? FocusTrap { get; init; }
}

public sealed record TextBlockElement(
    string Text,
    double FontSize = 14,
    FontWeight? Weight = null,
    Brush? Foreground = null,
    TextWrapping TextWrapping = TextWrapping.NoWrap,
    TextAlignment TextAlignment = TextAlignment.Left) : Element
{
    public string Content { get => Text; init => Text = value; }
    internal AutomationHeadingLevel HeadingLevel { get; init; }
}

public sealed record ButtonElement(
    string Text,
    Action? OnClick = null,
    bool IsEnabled = true,
    Brush? Background = null,
    Brush? Foreground = null,
    Thickness? Padding = null) : Element
{
    public string Label { get => Text; init => Text = value; }
    /// <summary>Optional command bound to the button's click behavior.</summary>
    public Command? Command { get; init; }
    /// <summary>Keeps a disabled button reachable by keyboard navigation.</summary>
    public bool IsDisabledFocusable { get; init; }
    public Element? ContentElement { get; init; }
    public override IReadOnlyList<Element> Children => ContentElement is null ? [] : [ContentElement];
}

/// <summary>
/// A WPF text box whose value can be controlled explicitly or left to the
/// native control.  An unset <see cref="Value"/> is intentionally different
/// from an explicit empty string: the former leaves the current user text
/// alone during reconciliation, while the latter clears it.
/// </summary>
/// <remarks>
/// The style arguments retain the original WPF element shape used by the
/// Gallery. The placeholder uses an adorner, tooltip and automation help text.
/// The header supplies the automation name on WPF.
/// </remarks>
public sealed record TextBoxElement(
    Optional<string> Value = default,
    Action<string>? OnChanged = null,
    string? PlaceholderText = null,
    string? Header = null,
    bool IsReadOnly = false,
    Brush? Background = null,
    Brush? Foreground = null,
    Thickness? Padding = null) : Element
{
    /// <summary>Optional format-as-you-type pipeline applied to native edits.</summary>
    public FormatterPipeline? FormatterPipeline { get; init; }

    /// <summary>Optional mask applied to native edits. Masked text is displayed with placeholders.</summary>
    public MaskEngine? MaskEngine { get; init; }

    /// <summary>Placeholder character used when <see cref="MaskEngine"/> is set.</summary>
    public char MaskPlaceholder { get; init; } = '_';

    /// <summary>
    /// Compatibility alias for the former WPF element shape.  Reading an
    /// unset value returns the empty string, while assigning the property is
    /// an explicit value assignment.
    /// </summary>
    public string? Text
    {
        get => Value.GetValueOrDefault(string.Empty);
        init => Value = Optional<string>.Of(value!);
    }

    /// <summary>Compatibility alias for the former callback name.</summary>
    public Action<string>? OnTextChanged
    {
        get => OnChanged;
        init => OnChanged = value;
    }

    /// <summary>
    /// Compatibility constructor for the original WPF element shape.  The
    /// preview.19 value/placeholder constructor remains the primary one, and
    /// Gallery callers can continue passing style arguments by name.
    /// </summary>
    public TextBoxElement(
        string Text,
        Action<string>? OnTextChanged = null,
        bool IsReadOnly = false,
        Brush? Background = null,
        Brush? Foreground = null,
        Thickness? Padding = null,
        string? PlaceholderText = null,
        string? Header = null)
        : this((Optional<string>)Text, OnTextChanged, PlaceholderText, Header,
            IsReadOnly, Background, Foreground, Padding)
    {
    }
}

public sealed record CheckBoxElement(
    Optional<bool?> IsChecked = default,
    Action<bool>? OnIsCheckedChanged = null,
    string? Label = null) : Element
{
    public CheckBoxElement(string Text, bool? IsChecked = false, Action<bool?>? OnCheckedChanged = null,
        bool IsEnabled = true) : this(Optional<bool?>.Of(IsChecked), null, Text)
    {
        OnCheckedStateChanged = OnCheckedChanged;
        this.IsEnabled = IsEnabled;
    }
    public bool IsEnabled { get; init; } = true;
    public bool IsThreeState { get; init; }
    public bool? CheckedState => IsChecked.GetValueOrDefault();
    public Action<bool?>? OnCheckedStateChanged { get; init; }
    public Element? ContentElement { get; init; }
    public override IReadOnlyList<Element> Children => ContentElement is null ? [] : [ContentElement];
}

public sealed record SliderElement(
    Optional<double> Value = default,
    double Min = 0,
    double Max = 100,
    Action<double>? OnValueChanged = null,
    bool IsEnabled = true) : Element
{
    public double Minimum => Min;
    public double Maximum => Max;
}

public sealed record ProgressBarElement(
    double Value = 0,
    double Minimum = 0,
    double Maximum = 100,
    bool IsIndeterminate = false) : Element;

public sealed record SeparatorElement : Element;

public record StackPanelElement(
    Orientation Orientation,
    IReadOnlyList<Element> Items,
    double Spacing = 8) : Element
{
    public override IReadOnlyList<Element> Children => Items;
}

public sealed record StackElement(Orientation Orientation, IReadOnlyList<Element> Items, double Spacing = 8)
    : StackPanelElement(Orientation, Items, Spacing);

public sealed record GridElement(
    IReadOnlyList<Element> Items,
    IReadOnlyList<GridLength> Columns,
    IReadOnlyList<GridLength> Rows) : Element
{
    public GridDefinition? Definition { get; init; }
    public override IReadOnlyList<Element> Children => Items;
}

public sealed record BorderElement(
    Element? Child,
    Brush? Background = null,
    Brush? BorderBrush = null,
    Thickness? BorderThickness = null,
    CornerRadius? CornerRadius = null,
    Thickness? Padding = null) : Element
{
    public override IReadOnlyList<Element> Children => Child is null ? Array.Empty<Element>() : [Child];
}

public sealed record ScrollViewerElement(
    Element Child,
    ScrollBarVisibility VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    ScrollBarVisibility HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled) : Element
{
    public override IReadOnlyList<Element> Children => [Child];
}

/// <summary>Dependency-property value passed to a generated WPF control factory.</summary>
public readonly record struct WpfDependencyPropertyValue(DependencyProperty Property, object? Value)
{
    /// <summary>Creates a value that clears the local value and restores WPF style/resource lookup.</summary>
    public static WpfDependencyPropertyValue Clear(DependencyProperty property) =>
        new(property, DependencyProperty.UnsetValue);
}

/// <summary>Ordinary CLR property value for native WPF properties that are not dependency properties.</summary>
public readonly record struct WpfClrPropertyValue(System.Reflection.PropertyInfo Property, object? Value);

/// <summary>Routed-event callback passed to a generated WPF control factory.</summary>
public sealed record WpfEventHandler(
    System.Reflection.EventInfo Event,
    Action<FrameworkElement, EventArgs> Callback);

/// <summary>
/// A generic native WPF control node. The source generator emits typed factory
/// methods that construct this node from dependency properties and routed events.
/// </summary>
public sealed record NativeControlElement(
    Type ControlType,
    IReadOnlyList<WpfDependencyPropertyValue> Properties,
    IReadOnlyList<WpfClrPropertyValue> ClrProperties,
    IReadOnlyList<WpfEventHandler> Events,
    IReadOnlyList<Element> Items) : Element
{
    /// <summary>Optional Grid row definitions, supplied for markup-style Grid elements.</summary>
    public IReadOnlyList<GridLength>? GridRows { get; init; }

    /// <summary>Optional Grid column definitions, supplied for markup-style Grid elements.</summary>
    public IReadOnlyList<GridLength>? GridColumns { get; init; }

    /// <summary>Optional Reactor element used as the header of a WPF headered control.</summary>
    public Element? HeaderElement { get; init; }

    /// <summary>Resources local to this native element, such as source-page styles and templates.</summary>
    public IReadOnlyDictionary<object, object?>? Resources { get; init; }

    /// <summary>Inline content for native WPF TextBlock elements.</summary>
    public IReadOnlyList<WpfInlineSpec>? Inlines { get; init; }

    public override IReadOnlyList<Element> Children => HeaderElement is null ? Items : [HeaderElement, .. Items];
}

/// <summary>
/// Hosts an already-created WPF visual as an opaque Reactor node. The reconciler
/// preserves the visual's own children, namescope, bindings, templates, and event
/// connections. This is useful when adapting existing WPF controls or pages.
/// </summary>
public sealed record WpfNativeInstanceElement(FrameworkElement Instance) : Element;

/// <summary>Immutable description of a WPF inline document fragment.</summary>
public sealed record WpfInlineSpec(
    Type InlineType,
    string? Text = null,
    IReadOnlyList<WpfNamedProperty>? Properties = null,
    IReadOnlyList<WpfInlineSpec>? Children = null,
    IReadOnlyList<WpfInlineEventHandler>? Events = null);

/// <summary>Event callback attached to a WPF inline such as Hyperlink.</summary>
public sealed record WpfInlineEventHandler(string Name, Action<object, EventArgs> Callback);

/// <summary>Declares a native WPF control factory for source generation.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class GenerateWpfControlFactoryAttribute(Type controlType, string methodName) : Attribute
{
    public Type ControlType { get; } = controlType;
    public string MethodName { get; } = methodName;
    public string[] Events { get; set; } = [];
    public string[] IncludeProperties { get; set; } = [];
    public string[] ExcludeProperties { get; set; } = [];
}
