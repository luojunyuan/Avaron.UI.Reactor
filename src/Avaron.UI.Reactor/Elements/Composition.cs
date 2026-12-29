using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public interface IReactorKeyed { string Key { get; } }

public sealed record GridDefinition(GridSize[] Columns, GridSize[] Rows)
{
    public GridDefinition(string[] columns, string[] rows) : this(Parse(columns), Parse(rows)) { }

    private static GridSize[] Parse(string[] sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        return Array.ConvertAll(sizes, GridSize.Parse);
    }
}

public sealed record EmptyElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public static EmptyElement Instance { get; } = new();
    internal override FrameworkElement Create() => new Border();
    internal override void Patch(FrameworkElement control, Element? previous) => control.Visibility = Visibility.Collapsed;
}

public sealed record GroupElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);
    /// <summary>Children are retained as an array so record construction and
    /// deconstruction stay compatible with the upstream Group(Children) shape.</summary>
    public Element[] Items { get; init; }

    public GroupElement(Element[] Children)
    {
        Items = Children ?? throw new ArgumentNullException(nameof(Children));
    }

    public void Deconstruct(out Element[] Children) => Children = Items;

    public new Element[] Children
    {
        get => Items;
        init => Items = value ?? throw new ArgumentNullException(nameof(value));
    }
    internal override IReadOnlyList<Element> ReadChildren() => Items;
    internal override FrameworkElement Create() => new StackPanel();
    internal override void Patch(FrameworkElement control, Element? previous) { /* Children are reconciled as a panel at the root. */ }
}

public sealed record ProgressElement(double? Value = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public bool IsIndeterminate => Value is null;
    public double Minimum { get; init; }
    public double Maximum { get; init; } = 100;
    public bool ShowError { get; init; }
    public bool ShowPaused { get; init; }
    internal override FrameworkElement Create() => new ProgressBar();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var bar = (ProgressBar)control;
        bar.Minimum = Minimum;
        bar.Maximum = Maximum;
        bar.IsIndeterminate = IsIndeterminate;
        bar.Value = Value ?? Minimum;
        if (ShowError || ShowPaused)
            bar.Foreground = ShowError ? Brushes.Firebrick : Brushes.DarkGoldenrod;
        else if (previous is ProgressElement { ShowError: true } or ProgressElement { ShowPaused: true })
            bar.ClearValue(ProgressBar.ForegroundProperty);
    }
}

public sealed record ScrollViewElement(Element Child) : Element
{
    public ScrollingContentOrientation ContentOrientation { get; init; } = ScrollingContentOrientation.Vertical;
    public ScrollingScrollBarVisibility HorizontalScrollBarVisibility { get; init; } = ScrollingScrollBarVisibility.Auto;
    public ScrollingScrollBarVisibility VerticalScrollBarVisibility { get; init; } = ScrollingScrollBarVisibility.Auto;
    public ScrollingScrollMode HorizontalScrollMode { get; init; } = ScrollingScrollMode.Auto;
    public ScrollingScrollMode VerticalScrollMode { get; init; } = ScrollingScrollMode.Auto;
    public ScrollingZoomMode ZoomMode { get; init; } = ScrollingZoomMode.Disabled;
    public double MinZoomFactor { get; init; } = 0.1;
    public double MaxZoomFactor { get; init; } = 10.0;
    public double HorizontalAnchorRatio { get; init; }
    public double VerticalAnchorRatio { get; init; }

    public Action? OnViewChanged { get; init; }

    public override IReadOnlyList<Element> Children => [Child];
}

public static partial class Factories
{
    public static Element Empty() => EmptyElement.Instance;
    public static Element Group(params Element?[] children) => new GroupElement(KeepElements(children));
    public static Element When(bool condition, Func<Element> then) => condition ? then() : Empty();
    public static Element If(bool condition, Func<Element> then, Func<Element>? otherwise = null) =>
        condition ? then() : otherwise?.Invoke() ?? Empty();
    public static Element Expr(Func<Element?> render) => render() ?? Empty();
    public static Element ForEach<T>(IEnumerable<T> items, Func<T, Element> render) =>
        ForEach(items, (value, _) => render(value));
    public static Element ForEach<T>(IEnumerable<T> items, Func<T, int, Element> render) =>
        Group(items.Select((item, index) =>
        {
            var el = render(item, index);
            return item is IReactorKeyed keyed && el.Key is null ? el.WithKey(keyed.Key) : el;
        }).ToArray());

    public static GridElement Grid(GridSize[] columns, GridSize[] rows, params Element?[] children)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);
        return new GridElement(new GridDefinition(columns, rows), KeepElements(children));
    }

    public static GridElement UniformGrid(Orientation orientation, params Element[] items) =>
        TrackGrid(orientation, items, Enumerable.Repeat(GridSize.Star(), items.Length).ToArray());

    public static GridElement InterspersedGrid(Orientation orientation, Element[] items, double[] proportions,
        double separatorSize, Func<int, Element> separatorFactory)
    {
        if (items.Length == 0) return Grid(Array.Empty<GridSize>(), Array.Empty<GridSize>());
        if (items.Length != proportions.Length) throw new ArgumentException("Expected one proportion per item.");
        var cells = new Element[2 * items.Length - 1];
        var tracks = new GridSize[cells.Length];
        for (int i = 0; i < items.Length; i++)
        {
            tracks[2 * i] = GridSize.Star(proportions[i]);
            cells[2 * i] = items[i];
            if (i == items.Length - 1) break;
            tracks[2 * i + 1] = GridSize.Px(separatorSize);
            cells[2 * i + 1] = separatorFactory(i);
        }
        return TrackGrid(orientation, cells, tracks);
    }

    private static GridElement TrackGrid(Orientation orientation, Element[] items, GridSize[] tracks)
    {
        bool horizontal = orientation == Orientation.Horizontal;
        var children = items.Select((e, i) => horizontal ? e.Grid(column: i) : e.Grid(row: i)).ToArray();
        GridSize[] other = [GridSize.Star()];
        return horizontal ? Grid(tracks, other, children) : Grid(other, tracks, children);
    }

    public static BorderElement Card(Element child) =>
        Border(child).Background(Theme.CardBackground).WithBorder(Theme.CardStroke).CornerRadius(8).Padding(16);
    public static ProgressElement Progress(double value) => new(value);
    public static ProgressElement ProgressIndeterminate() => new(null);
    public static ScrollViewElement ScrollView(Element child) => new(child);
    public static TextBlockElement Body(string content) => new(content);
    public static TextBlockElement BodyLarge(string content) => new(content, 18);
    public static TextBlockElement BodyStrong(string content) => new(content, 14, FontWeights.SemiBold);
    public static TextBlockElement Subtitle(string content) => new(content, 20, FontWeights.SemiBold);
    public static TextBlockElement Title(string content) => new(content, 28, FontWeights.SemiBold);
    public static TextBlockElement TitleLarge(string content) => new(content, 40, FontWeights.SemiBold);
    public static TextBlockElement Display(string content) => new(content, 68, FontWeights.SemiBold);
}
