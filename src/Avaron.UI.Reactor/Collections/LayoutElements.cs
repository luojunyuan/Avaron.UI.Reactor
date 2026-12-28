using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>A WPF WrapPanel equivalent of WinUI's VariableSizedWrapGrid.</summary>
public sealed record WrapGridElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Element[] Items { get; init; }

    public WrapGridElement(Element[] Children)
    {
        Items = Children ?? throw new ArgumentNullException(nameof(Children));
    }

    public void Deconstruct(out Element[] Children) => Children = Items;

    public int MaximumRowsOrColumns { get; init; } = -1;
    public Orientation Orientation { get; init; } = Orientation.Horizontal;
    public double ItemWidth { get; init; } = double.NaN;
    public double ItemHeight { get; init; } = double.NaN;

    public new Element[] Children
    {
        get => Items;
        init => Items = value ?? throw new ArgumentNullException(nameof(value));
    }
    internal override IReadOnlyList<Element> ReadChildren() => Items;

    internal override FrameworkElement Create() => new WrapGridPanel();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var panel = (WrapGridPanel)control;
        panel.Orientation = Orientation;
        panel.ItemWidth = ItemWidth;
        panel.ItemHeight = ItemHeight;
        panel.MaximumRowsOrColumns = MaximumRowsOrColumns;
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is not WrapPanel panel)
            return;

        for (var i = 0; i < panel.Children.Count && i < Items.Length; i++)
        {
            var span = CollectionAttached.GetWrapGrid(Items[i]);
            // WPF's WrapPanel has no span attached properties.  Keep the
            // values on the descriptor and make a best effort at the native
            // equivalent by scaling the item slot when a fixed item size is
            // in use.  The normal one-by-one case remains native WrapPanel
            // behavior and does not require a custom visual wrapper.
            if (span is null)
                continue;
            if (panel.Children[i] is FrameworkElement child)
            {
                if (!double.IsNaN(ItemWidth) && span.ColumnSpan > 1)
                    child.Width = ItemWidth * span.ColumnSpan;
                if (!double.IsNaN(ItemHeight) && span.RowSpan > 1)
                    child.Height = ItemHeight * span.RowSpan;
            }
        }
    }
}

/// <summary>A content scaling container backed by WPF <see cref="Viewbox"/>.</summary>
public sealed record ViewboxElement(Element Child) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Stretch? Stretch { get; init; }
    public StretchDirection? StretchDirection { get; init; }

    public override IReadOnlyList<Element> Children => [Child];

    internal override FrameworkElement Create() => new Viewbox();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var viewbox = (Viewbox)control;
        if (Stretch is { } stretch)
            viewbox.Stretch = stretch;
        else if (previous is ViewboxElement { Stretch: not null })
            viewbox.ClearValue(Viewbox.StretchProperty);

        if (StretchDirection is { } direction)
            viewbox.StretchDirection = direction;
        else if (previous is ViewboxElement { StretchDirection: not null })
            viewbox.ClearValue(Viewbox.StretchDirectionProperty);
    }
}

/// <summary>
/// A WrapPanel with the VariableSizedWrapGrid maximum-row/column setting
/// exposed for inspection and future layout refinement.  WrapPanel's native
/// measure/arrange remains the source of truth for WPF rendering.
/// </summary>
internal sealed class WrapGridPanel : WrapPanel
{
    public static readonly DependencyProperty MaximumRowsOrColumnsProperty =
        DependencyProperty.Register(nameof(MaximumRowsOrColumns), typeof(int), typeof(WrapGridPanel),
            new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int MaximumRowsOrColumns
    {
        get => (int)GetValue(MaximumRowsOrColumnsProperty);
        set => SetValue(MaximumRowsOrColumnsProperty, value);
    }
}

/// <summary>Canvas layout descriptor. Child coordinates are applied by the reconciler.</summary>
public sealed record CanvasElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Element[] Items { get; init; }

    public CanvasElement(Element[] Children)
    {
        Items = Children ?? throw new ArgumentNullException(nameof(Children));
    }

    public void Deconstruct(out Element[] Children) => Children = Items;

    public double? Width { get; init; }
    public double? Height { get; init; }
    public Brush? Background { get; init; }

    public new Element[] Children
    {
        get => Items;
        init => Items = value ?? throw new ArgumentNullException(nameof(value));
    }
    internal override IReadOnlyList<Element> ReadChildren() => Items;

    internal override FrameworkElement Create() => new Canvas();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var canvas = (Canvas)control;
        if (Width is { } width)
            canvas.Width = width;
        else if (previous is CanvasElement { Width: not null })
            canvas.ClearValue(FrameworkElement.WidthProperty);

        if (Height is { } height)
            canvas.Height = height;
        else if (previous is CanvasElement { Height: not null })
            canvas.ClearValue(FrameworkElement.HeightProperty);

        canvas.Background = Background;
    }
}
