using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Avaron.UI.Reactor.Hooks;

namespace Avaron.UI.Reactor;

/// <summary>
/// Immutable description of a WPF visual. Elements are created by the DSL and
/// translated into native controls by <see cref="ReactorHost"/>.
/// </summary>
public abstract record Element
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
    TextAlignment TextAlignment = TextAlignment.Left) : Element;

public sealed record ButtonElement(
    string Text,
    Action? OnClick = null,
    bool IsEnabled = true,
    Brush? Background = null,
    Brush? Foreground = null,
    Thickness? Padding = null) : Element;

public sealed record TextBoxElement(
    string Text = "",
    Action<string>? OnTextChanged = null,
    bool IsReadOnly = false,
    Brush? Background = null,
    Brush? Foreground = null,
    Thickness? Padding = null) : Element;

public sealed record CheckBoxElement(
    string Text,
    bool? IsChecked = false,
    Action<bool?>? OnCheckedChanged = null,
    bool IsEnabled = true) : Element;

public sealed record SliderElement(
    double Value = 0,
    double Minimum = 0,
    double Maximum = 100,
    Action<double>? OnValueChanged = null,
    bool IsEnabled = true) : Element;

public sealed record ProgressBarElement(
    double Value = 0,
    double Minimum = 0,
    double Maximum = 100,
    bool IsIndeterminate = false) : Element;

public sealed record SeparatorElement : Element;

public sealed record StackPanelElement(
    Orientation Orientation,
    IReadOnlyList<Element> Items,
    double Spacing = 8) : Element
{
    public override IReadOnlyList<Element> Children => Items;
}

public sealed record GridElement(
    IReadOnlyList<Element> Items,
    IReadOnlyList<GridLength> Columns,
    IReadOnlyList<GridLength> Rows) : Element
{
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
