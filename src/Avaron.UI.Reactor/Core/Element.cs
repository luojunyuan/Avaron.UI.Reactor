using System.Collections.Immutable;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    protected Element() { }
    protected Element(Thickness? padding)
    {
        if (padding is not null) Padding = padding;
    }

    /// <summary>Optional stable identity used when reconciling a list of children.</summary>
    public string? Key { get; init; }

    /// <summary>Source call site recorded by generated factories for diagnostics and tooling.</summary>
    public Diagnostics.SourceLocation? Source
    {
        get => Extensions?.CallSite;
        init => Extensions = (Extensions ?? new()) with { CallSite = value };
    }

    public Diagnostics.SourceLocation? CallSite
    {
        get => Source;
        init => Source = value;
    }

    /// <summary>Optional reference that receives this element's mounted native WPF control.</summary>
    public Ref<FrameworkElement?>? FrameworkElementRef { get; init; }

    /// <summary>Properties shared by all WPF elements.</summary>
    public ElementModifiers Modifiers { get; init; } = new();

    public ElementExtras? Extensions { get; internal init; }
    public Thickness? Margin { get => Modifiers.Margin; init => Modifiers = Modifiers with { Margin = value }; }
    public Thickness? Padding { get => Modifiers.Padding; init => Modifiers = Modifiers with { Padding = value }; }

    // The record copy retains attached values through subsequent fluent calls.
    // All writes are copy-on-write, including the original WPF property names.
    public IReadOnlyDictionary<Type, object>? Attached
    {
        get => Extensions?.Attached;
        init => Extensions = (Extensions ?? new ElementExtras()) with { Attached = value };
    }
    internal T? GetAttached<T>() where T : class => Attached?.GetValueOrDefault(typeof(T)) as T;
    internal Element SetAttached<T>(T value) where T : class => this with { Attached = WithAttached(value) };
    private IReadOnlyDictionary<Type, object> WithAttached<T>(T value) where T : class =>
        (Attached?.ToImmutableDictionary() ?? ImmutableDictionary<Type, object>.Empty).SetItem(typeof(T), value);

    private GridAttached Cell => GetAttached<GridAttached>() ?? new();
    public int GridRow { get => Cell.Row; init => Attached = WithAttached(Cell with { Row = value }); }
    public int GridColumn { get => Cell.Column; init => Attached = WithAttached(Cell with { Column = value }); }
    public int RowSpan { get => Cell.RowSpan; init => Attached = WithAttached(Cell with { RowSpan = value }); }
    public int ColumnSpan { get => Cell.ColumnSpan; init => Attached = WithAttached(Cell with { ColumnSpan = value }); }

    public double? CanvasLeft
    {
        get => GetAttached<CanvasAttached>()?.Left is double v && !double.IsNaN(v) ? v : null;
        init => Attached = WithAttached((GetAttached<CanvasAttached>() ?? new(double.NaN, double.NaN)) with { Left = value ?? double.NaN });
    }
    public double? CanvasTop
    {
        get => GetAttached<CanvasAttached>()?.Top is double v && !double.IsNaN(v) ? v : null;
        init => Attached = WithAttached((GetAttached<CanvasAttached>() ?? new(double.NaN, double.NaN)) with { Top = value ?? double.NaN });
    }

    /// <summary>Child elements rendered inside this element.</summary>
    public virtual IReadOnlyList<Element> Children => ReadChildren();
    // Array descriptors expose an init accessor while the renderer reads through Element.
    internal virtual IReadOnlyList<Element> ReadChildren() => Array.Empty<Element>();
}

public sealed partial record TextBlockElement(string Content) : Element
{
    public TextBlockElement(string Text, double? FontSize = null, FontWeight? Weight = null,
        Brush? Foreground = null, TextWrapping? TextWrapping = null, TextAlignment? TextAlignment = null)
        : this(Text)
    {
        this.FontSize = FontSize;
        this.Weight = Weight;
        this.Foreground = Foreground;
        this.TextWrapping = TextWrapping;
        this.TextAlignment = TextAlignment;
    }

    public string Text { get => Content; init => Content = value; }
    public double? FontSize { get; init; }
    public FontWeight? Weight { get; init; }
    public Brush? Foreground { get; init; }
    public TextWrapping? TextWrapping { get; init; }
    public TextAlignment? TextAlignment { get; init; }
    internal AutomationHeadingLevel HeadingLevel { get; init; }
}

public sealed record ButtonElement(string Label, Action? OnClick = null) : Element
{
    public ButtonElement(string Label) : this(Label, null) { }

    public ButtonElement(string Text, Action? OnClick = null, bool IsEnabled = true,
        Brush? Background = null, Brush? Foreground = null, Thickness? Padding = null) : this(Text, OnClick)
    {
        this.IsEnabled = IsEnabled;
        this.Background = Background;
        this.Foreground = Foreground;
        if (Padding is not null) this.Padding = Padding;
    }

    public string Text { get => Label; init => Label = value; }
    public bool IsEnabled { get; init; } = true;
    public Brush? Background { get; init; }
    public Brush? Foreground { get; init; }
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
    string? PlaceholderText = null) : Element
{
    public string? Header { get; init; }
    public bool? IsReadOnly { get; init; }
    public bool? AcceptsReturn { get; init; }
    public TextWrapping? TextWrapping { get; init; }
    public Action<string, int, int>? OnSelectionChanged { get; init; }
    public int? SelectionStart { get; init; }
    public int? SelectionLength { get; init; }
    public int MaxLength { get; init; }
    public bool? IsSpellCheckEnabled { get; init; }
    public CharacterCasing CharacterCasing { get; init; }
    public TextAlignment TextAlignment { get; init; } = TextAlignment.Left;
    public string? Description { get; init; }
    public Brush? Background { get; init; }
    public Brush? Foreground { get; init; }

    public TextBoxElement(Optional<string> Value, Action<string>? OnChanged, string? PlaceholderText,
        string? Header, bool IsReadOnly = false, Brush? Background = null,
        Brush? Foreground = null, Thickness? Padding = null) : this(Value, OnChanged, PlaceholderText)
    {
        this.Header = Header;
        this.IsReadOnly = IsReadOnly;
        this.Background = Background;
        this.Foreground = Foreground;
        if (Padding is not null) this.Padding = Padding;
    }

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
    public bool? CheckedState { get; init; }
    public Action<bool?>? OnCheckedStateChanged { get; init; }
    public Element? ContentElement { get; init; }
    public override IReadOnlyList<Element> Children => ContentElement is null ? [] : [ContentElement];
}

public sealed record SliderElement(
    Optional<double> Value = default,
    double Min = 0,
    double Max = 100,
    Action<double>? OnValueChanged = null) : Element
{
    public SliderElement(Optional<double> Value, double Min, double Max,
        Action<double>? OnValueChanged, bool IsEnabled) : this(Value, Min, Max, OnValueChanged) =>
        this.IsEnabled = IsEnabled;

    public bool IsEnabled { get; init; } = true;
    public double StepFrequency { get; init; } = 1;
    public string? Header { get; init; }
    public Orientation Orientation { get; init; } = Orientation.Horizontal;
    public double TickFrequency { get; init; }
    public TickPlacement TickPlacement { get; init; } = TickPlacement.None;
    public SliderSnapsTo SnapsTo { get; init; } = SliderSnapsTo.StepValues;
    public bool IsThumbToolTipEnabled { get; init; } = true;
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

public sealed record StackElement : StackPanelElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new Orientation Orientation { get => base.Orientation; init => base.Orientation = value; }
    public new double Spacing { get => base.Spacing; init => base.Spacing = value; }
    public new Element[] Children
    {
        get => Items as Element[] ?? Items.ToArray();
        init => Items = value ?? throw new ArgumentNullException(nameof(value));
    }

    public StackElement(Orientation Orientation, Element[] Children)
        : this(Orientation, Children, 8) { }

    public StackElement(Orientation Orientation, Element[] Children, double Spacing = 8)
        : base(Orientation, Children ?? throw new ArgumentNullException(nameof(Children)), Spacing) { }

    public StackElement(Orientation Orientation, IReadOnlyList<Element> Items, double Spacing = 8)
        : base(Orientation, Items as Element[] ?? Items?.ToArray() ?? throw new ArgumentNullException(nameof(Items)), Spacing) { }

    public void Deconstruct(out Orientation Orientation, out Element[] Children) =>
        (Orientation, Children) = (this.Orientation, Items as Element[] ?? Items.ToArray());

    public HorizontalAlignment? HorizontalAlignment
    {
        get => Modifiers.HorizontalAlignment;
        init => Modifiers = Modifiers with { HorizontalAlignment = value };
    }

    public VerticalAlignment? VerticalAlignment
    {
        get => Modifiers.VerticalAlignment;
        init => Modifiers = Modifiers with { VerticalAlignment = value };
    }

}

public sealed record GridElement(
    IReadOnlyList<Element> Items,
    IReadOnlyList<GridLength> Columns,
    IReadOnlyList<GridLength> Rows) : Element
{
    public GridElement(
        Element[] Children,
        IReadOnlyList<GridLength> Columns,
        IReadOnlyList<GridLength> Rows)
        : this((IReadOnlyList<Element>)(Children ?? throw new ArgumentNullException(nameof(Children))), Columns, Rows) { }

    public GridElement(GridDefinition Definition, Element[] Children)
        : this(Children, Array.ConvertAll(Definition.Columns, static track => (GridLength)track),
            Array.ConvertAll(Definition.Rows, static track => (GridLength)track)) => this.Definition = Definition;

    public GridDefinition? Definition { get; init; }
    public double ColumnSpacing { get; init; }
    public double RowSpacing { get; init; }

    public void Deconstruct(out GridDefinition Definition, out Element[] Children)
    {
        Definition = this.Definition ?? new GridDefinition(
            Columns.Select(ToTrack).ToArray(), Rows.Select(ToTrack).ToArray());
        Children = Items as Element[] ?? Items.ToArray();

        static GridSize ToTrack(GridLength length) => length.IsAuto ? GridSize.Auto
            : length.IsStar ? GridSize.Star(length.Value) : GridSize.Px(length.Value);
    }
    public new Element[] Children
    {
        get => Items as Element[] ?? Items.ToArray();
        init => Items = value ?? throw new ArgumentNullException(nameof(value));
    }
    internal override IReadOnlyList<Element> ReadChildren() => Items;
}

public sealed record BorderElement(Element? Child) : Element
{
    public BorderElement(Element? Child, Brush? Background = null, Brush? BorderBrush = null,
        Thickness? BorderThickness = null, CornerRadius? CornerRadius = null, Thickness? Padding = null) : this(Child)
    {
        this.Background = Background;
        this.BorderBrush = BorderBrush;
        if (BorderThickness is { } t)
        {
            if (t.Left == t.Top && t.Left == t.Right && t.Left == t.Bottom) this.BorderThickness = t.Left;
            else NativeThickness = t;
        }
        if (CornerRadius is { } r)
        {
            if (r.TopLeft == r.TopRight && r.TopLeft == r.BottomLeft && r.TopLeft == r.BottomRight) this.CornerRadius = r.TopLeft;
            else NativeRadius = r;
        }
        if (Padding is not null) this.Padding = Padding;
    }

    public Brush? Background { get; init; }
    public Brush? BorderBrush { get; init; }
    public double? BorderThickness { get; init; }
    public double? CornerRadius { get; init; }
    internal Thickness? NativeThickness { get; init; }
    internal CornerRadius? NativeRadius { get; init; }
    public override IReadOnlyList<Element> Children => Child is null ? Array.Empty<Element>() : [Child];
}

public sealed record ScrollViewerElement(
    Element Child) : Element
{
    /// <summary>Preferred axis for the scrolling content.</summary>
    public Orientation Orientation { get; init; } = Orientation.Vertical;

    public ScrollBarVisibility HorizontalScrollBarVisibility { get; init; } = ScrollBarVisibility.Auto;
    public ScrollBarVisibility VerticalScrollBarVisibility { get; init; } = ScrollBarVisibility.Auto;

    /// <summary>Controls whether horizontal panning is available.</summary>
    public ScrollMode HorizontalScrollMode { get; init; } = ScrollMode.Auto;

    /// <summary>Controls whether vertical panning is available.</summary>
    public ScrollMode VerticalScrollMode { get; init; } = ScrollMode.Auto;

    /// <summary>Enables the WPF zoom gesture adapter when set to <see cref="ZoomMode.Enabled"/>.</summary>
    public ZoomMode ZoomMode { get; init; } = ZoomMode.Disabled;

    /// <summary>Raised when the WPF scroll offsets or viewport change.</summary>
    public Action<ScrollViewerViewChangedEventArgs>? OnViewChanged { get; init; }

    // Kept for source compatibility with the pre-preview.19 WPF constructor;
    // the upstream public shape exposes these as init properties instead.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public ScrollViewerElement(Element child, ScrollBarVisibility verticalScrollBarVisibility,
        ScrollBarVisibility horizontalScrollBarVisibility) : this(child)
    {
        VerticalScrollBarVisibility = verticalScrollBarVisibility;
        HorizontalScrollBarVisibility = horizontalScrollBarVisibility;
    }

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
