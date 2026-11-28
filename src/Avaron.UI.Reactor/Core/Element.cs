using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>
/// Immutable description of a WPF visual. Elements are created by the DSL and
/// translated into native controls by <see cref="ReactorHost"/>.
/// </summary>
public abstract record Element
{
    /// <summary>Optional stable identity used when reconciling a list of children.</summary>
    public string? Key { get; init; }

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
