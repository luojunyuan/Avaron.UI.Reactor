using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor;

public sealed record VirtualListElement : Element
{
    public required int ItemCount { get; init; }
    public required Func<int, Element> RenderItem { get; init; }
    public Func<int, string>? GetItemKey { get; init; }
    public double? ItemHeight { get; init; }
    public double EstimatedItemHeight { get; init; } = 40;
    public double Spacing { get; init; }
    public new Action<VirtualListRef>? Ref { get; init; }
    public Action<int, int>? OnVisibleRangeChanged { get; init; }
    internal Orientation Axis { get; init; } = Orientation.Vertical;
}

public sealed class VirtualListRef
{
    internal ScrollViewer? Scroller;
    internal Func<int, double>? Offset;
    internal bool Horizontal;
    private ItemsRepeater? _repeater;

    /// <summary>Underlying WPF repeater handle, when the host exposes one.</summary>
    public ItemsRepeater? Repeater => _repeater;

    internal void AttachRepeater(ItemsRepeater? repeater) => _repeater = repeater;

    public double ScrollOffset => Horizontal ? Scroller?.HorizontalOffset ?? 0 : Scroller?.VerticalOffset ?? 0;
    public void ScrollToIndex(int index)
    {
        if (Offset is not null) RestoreScrollOffset(Offset(index));
    }
    public void RestoreScrollOffset(double offset)
    {
        if (Horizontal) Scroller?.ScrollToHorizontalOffset(offset);
        else Scroller?.ScrollToVerticalOffset(offset);
    }
}

public static partial class Factories
{
    public static ComponentElement<VirtualListElement> VirtualList(int itemCount, Func<int, Element> renderItem,
        Func<int, string>? getItemKey = null, double? itemHeight = null, double estimatedItemHeight = 40,
        double spacing = 0, Action<VirtualListRef>? @ref = null, Action<int, int>? onVisibleRangeChanged = null) =>
        Component<VirtualListComponent, VirtualListElement>(new()
        {
            ItemCount = itemCount, RenderItem = renderItem, GetItemKey = getItemKey, ItemHeight = itemHeight,
            EstimatedItemHeight = estimatedItemHeight, Spacing = spacing,
            Ref = @ref, OnVisibleRangeChanged = onVisibleRangeChanged
        }).WithKey($"vl-{itemCount}");
}

/// <summary>Only creates elements for the viewport and a one-row overscan on either side.</summary>
public sealed class VirtualListComponent : Component<VirtualListElement>
{
    private readonly VirtualListRef _ref = new();
    private readonly ItemsRepeater _repeater = new();
    private readonly Dictionary<int, double> _measured = [];
    private double _viewport, _cross, _offset;
    private int _first = -1, _last = -1;
    private Action? _invalidate;
    private bool _queued;

    private double Position(int index)
    {
        var props = Props;
        var size = props.ItemHeight ?? props.EstimatedItemHeight;
        var y = index * (size + props.Spacing);
        if (!props.ItemHeight.HasValue)
            foreach (var (row, measured) in _measured)
                if (row < index) y += measured - size;
        return y;
    }

    private int Row(double offset)
    {
        int lo = 0, hi = Math.Max(0, Props.ItemCount - 1);
        while (lo < hi)
        {
            int mid = lo + (hi - lo + 1) / 2;
            if (Position(mid) <= offset) lo = mid;
            else hi = mid - 1;
        }
        return lo;
    }

    private void Capture(object sender, ScrollChangedEventArgs args)
    {
        if (!ReferenceEquals(sender, args.OriginalSource)) return;
        _offset = _ref.Horizontal ? args.HorizontalOffset : args.VerticalOffset;
        _viewport = _ref.Horizontal ? args.ViewportWidth : args.ViewportHeight;
        _cross = _ref.Horizontal ? args.ViewportHeight : args.ViewportWidth;
        Queue();
    }

    private void Queue()
    {
        if (_queued || _ref.Scroller is not { } scroller) return;
        _queued = true;
        scroller.Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () =>
        {
            _queued = false;
            _invalidate?.Invoke();
        });
    }

    public override Element Render()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(Props.ItemCount);
        var estimate = Props.ItemHeight ?? Props.EstimatedItemHeight;
        if (!double.IsFinite(estimate) || estimate <= 0 || !double.IsFinite(Props.Spacing) || Props.Spacing < 0)
            throw new ArgumentOutOfRangeException(nameof(Props), "Item extent must be positive and spacing non-negative.");
        var (_, refresh) = UseReducer(0);
        _invalidate = () => refresh(i => i + 1);
        bool horizontal = Props.Axis == Orientation.Horizontal;
        _ref.Horizontal = horizontal;
        _ref.Offset = i => Position(Math.Clamp(i, 0, Math.Max(Props.ItemCount - 1, 0)));
        _ref.AttachRepeater(_repeater);
        var first = Row(_offset);
        var last = Props.ItemCount == 0 ? -1 : Row(Math.Max(_offset, _offset + _viewport - 0.001));
        UseEffect(() =>
        {
            Props.Ref?.Invoke(_ref);
            return () =>
            {
                if (_ref.Scroller is { } scroll) scroll.ScrollChanged -= Capture;
                _ref.Scroller = null;
                _ref.Offset = null;
                _ref.AttachRepeater(null);
                _invalidate = null;
            };
        });
        UseEffect(() =>
        {
            if (_first == first && _last == last || _viewport <= 0) return;
            _first = first;
            _last = last;
            Props.OnVisibleRangeChanged?.Invoke(first, last);
        }, first, last, _viewport);

        var cells = new List<Element>();
        for (int i = Math.Max(0, first - 1); i < Math.Min(Props.ItemCount, last + 2); i++)
        {
            int index = i;
            Element row = Props.RenderItem(i).WithKey(Props.GetItemKey?.Invoke(i) ?? i.ToString());
            double position = Position(i);
            row = horizontal ? row.Canvas(left: position) : row.Canvas(top: position);
            if (_cross > 0) row = horizontal ? row.Height(_cross) : row.Width(_cross);
            if (Props.ItemHeight is double exact)
                row = horizontal ? row.Width(exact) : row.Height(exact);
            else row = row.OnSizeChanged((_, e) =>
            {
                double length = horizontal ? e.NewSize.Width : e.NewSize.Height;
                if (length <= 0 || Math.Abs(_measured.GetValueOrDefault(index, estimate) - length) < 0.01) return;
                _measured[index] = length;
                Queue();
            });
            cells.Add(row);
        }
        var extent = Math.Max(0, Position(Props.ItemCount) - Props.Spacing);
        var canvas = Canvas(cells.ToArray());
        var content = horizontal ? canvas.Width(extent) : canvas.Height(extent);
        return new ScrollViewerElement(content,
            horizontal ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
            horizontal ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled).OnMount(fe =>
        {
            _ref.Scroller = (ScrollViewer)fe;
            _ref.Scroller.ScrollChanged += Capture;
        });
    }
}
