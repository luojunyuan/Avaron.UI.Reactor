using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Pull direction used by <see cref="RefreshContainerElement"/>.</summary>
public enum RefreshPullDirection
{
    TopToBottom,
    BottomToTop,
    LeftToRight,
    RightToLeft,
}

public enum SwipeMode
{
    Reveal,
    Execute,
}

public enum SwipeBehaviorOnInvoked
{
    Auto,
    Close,
    RemainOpen,
}

/// <summary>Data for a button exposed by a <see cref="SwipeControlElement"/>.</summary>
public sealed record SwipeItemData(
    string Text,
    Action? OnInvoked = null,
    IconSource? IconSource = null,
    Brush? Background = null,
    Brush? Foreground = null,
    SwipeBehaviorOnInvoked BehaviorOnInvoked = SwipeBehaviorOnInvoked.Auto);

/// <summary>Attached relative layout constraints. The constraints are resolved after all children mount.</summary>
public sealed record RelativePanelAttached(string Name)
{
    public string? RightOf { get; init; }
    public string? Below { get; init; }
    public string? LeftOf { get; init; }
    public string? Above { get; init; }
    public string? AlignLeftWith { get; init; }
    public string? AlignRightWith { get; init; }
    public string? AlignTopWith { get; init; }
    public string? AlignBottomWith { get; init; }
    public string? AlignHorizontalCenterWith { get; init; }
    public string? AlignVerticalCenterWith { get; init; }
    public bool AlignLeftWithPanel { get; init; }
    public bool AlignRightWithPanel { get; init; }
    public bool AlignTopWithPanel { get; init; }
    public bool AlignBottomWithPanel { get; init; }
    public bool AlignHorizontalCenterWithPanel { get; init; }
    public bool AlignVerticalCenterWithPanel { get; init; }
}

internal static class RelativePanelAttachmentStore
{
    private static readonly ConditionalWeakTable<Element, Holder> Values = new();
    private sealed class Holder
    {
        public RelativePanelAttached Value = null!;
    }

    public static void Set(Element element, RelativePanelAttached value) => Values.GetOrCreateValue(element).Value = value;
    public static RelativePanelAttached? Get(Element element) => Values.TryGetValue(element, out var value) ? value.Value : null;
}

/// <summary>Canvas based implementation of WinUI RelativePanel attached constraints.</summary>
public class RelativePanel : Canvas
{
    internal RelativePanelElement? CurrentElement { get; set; }

    internal void ApplyConstraints(IReadOnlyList<Element> elements)
    {
        var names = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
        for (var i = 0; i < elements.Count && i < Children.Count; i++)
        {
            if (Children[i] is FrameworkElement child && RelativePanelAttachmentStore.Get(elements[i]) is { } attached)
                names[attached.Name] = child;
        }

        var positions = new Dictionary<FrameworkElement, Point>();
        for (var i = 0; i < elements.Count && i < Children.Count; i++)
        {
            if (Children[i] is not FrameworkElement child)
                continue;
            var attached = RelativePanelAttachmentStore.Get(elements[i]);
            if (attached is null)
                continue;

            var x = Canvas.GetLeft(child);
            var y = Canvas.GetTop(child);
            if (double.IsNaN(x)) x = 0;
            if (double.IsNaN(y)) y = 0;
            var width = DesiredWidth(child);
            var height = DesiredHeight(child);

            if (attached.RightOf is { } right && names.TryGetValue(right, out var rightControl))
                x = PositionOf(rightControl, positions).X + DesiredWidth(rightControl);
            if (attached.LeftOf is { } left && names.TryGetValue(left, out var leftControl))
                x = PositionOf(leftControl, positions).X - width;
            if (attached.Below is { } below && names.TryGetValue(below, out var belowControl))
                y = PositionOf(belowControl, positions).Y + DesiredHeight(belowControl);
            if (attached.Above is { } above && names.TryGetValue(above, out var aboveControl))
                y = PositionOf(aboveControl, positions).Y - height;

            if (attached.AlignLeftWith is { } alignLeft && names.TryGetValue(alignLeft, out var leftAligned))
                x = PositionOf(leftAligned, positions).X;
            if (attached.AlignRightWith is { } alignRight && names.TryGetValue(alignRight, out var rightAligned))
                x = PositionOf(rightAligned, positions).X + DesiredWidth(rightAligned) - width;
            if (attached.AlignTopWith is { } alignTop && names.TryGetValue(alignTop, out var topAligned))
                y = PositionOf(topAligned, positions).Y;
            if (attached.AlignBottomWith is { } alignBottom && names.TryGetValue(alignBottom, out var bottomAligned))
                y = PositionOf(bottomAligned, positions).Y + DesiredHeight(bottomAligned) - height;
            if (attached.AlignHorizontalCenterWith is { } centerX && names.TryGetValue(centerX, out var centerControl))
                x = PositionOf(centerControl, positions).X + (DesiredWidth(centerControl) - width) / 2;
            if (attached.AlignVerticalCenterWith is { } centerY && names.TryGetValue(centerY, out var centerYControl))
                y = PositionOf(centerYControl, positions).Y + (DesiredHeight(centerYControl) - height) / 2;

            if (attached.AlignLeftWithPanel) x = 0;
            if (attached.AlignTopWithPanel) y = 0;
            if (attached.AlignRightWithPanel && !double.IsInfinity(ActualWidth)) x = Math.Max(0, ActualWidth - width);
            if (attached.AlignBottomWithPanel && !double.IsInfinity(ActualHeight)) y = Math.Max(0, ActualHeight - height);
            if (attached.AlignHorizontalCenterWithPanel && !double.IsInfinity(ActualWidth)) x = Math.Max(0, (ActualWidth - width) / 2);
            if (attached.AlignVerticalCenterWithPanel && !double.IsInfinity(ActualHeight)) y = Math.Max(0, (ActualHeight - height) / 2);

            positions[child] = new Point(x, y);
            Canvas.SetLeft(child, x);
            Canvas.SetTop(child, y);
        }

        static Point PositionOf(FrameworkElement child, Dictionary<FrameworkElement, Point> positions) =>
            positions.TryGetValue(child, out var point)
                ? point
                : new Point(double.IsNaN(Canvas.GetLeft(child)) ? 0 : Canvas.GetLeft(child), double.IsNaN(Canvas.GetTop(child)) ? 0 : Canvas.GetTop(child));

        static double DesiredWidth(FrameworkElement child) => child.ActualWidth > 0 ? child.ActualWidth : double.IsNaN(child.Width) ? child.DesiredSize.Width : child.Width;
        static double DesiredHeight(FrameworkElement child) => child.ActualHeight > 0 ? child.ActualHeight : double.IsNaN(child.Height) ? child.DesiredSize.Height : child.Height;
    }
}

public sealed record RelativePanelElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Element[] Items { get; init; }

    public RelativePanelElement(Element[] Children)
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
    internal override FrameworkElement Create() => new RelativePanel();
    internal override void Patch(FrameworkElement control, Element? previous) => ((RelativePanel)control).CurrentElement = this;
    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is RelativePanel panel)
            panel.ApplyConstraints(Items);
    }
}

/// <summary>WPF parallax host that translates its child from a ScrollViewer offset.</summary>
public class ParallaxView : Border
{
    internal ParallaxViewElement? CurrentElement { get; set; }
    private ScrollViewer? _source;

    internal void AttachSource(UIElement? source)
    {
        var viewer = source as ScrollViewer;
        if (viewer is null)
        {
            for (var parent = VisualTreeHelper.GetParent(this); parent is not null; parent = VisualTreeHelper.GetParent(parent))
                if (parent is ScrollViewer candidate) { viewer = candidate; break; }
        }

        if (ReferenceEquals(_source, viewer)) return;
        if (_source is not null) _source.ScrollChanged -= OnScrollChanged;
        _source = viewer;
        if (_source is not null) _source.ScrollChanged += OnScrollChanged;
        ApplyOffset();
    }

    private void OnScrollChanged(object sender, ScrollChangedEventArgs e) => ApplyOffset();
    private void ApplyOffset()
    {
        if (CurrentElement is not { } element || Child is not UIElement child)
            return;
        var vertical = _source?.VerticalOffset ?? 0;
        var horizontal = _source?.HorizontalOffset ?? 0;
        var verticalRange = element.VerticalSourceEndOffset > element.VerticalSourceStartOffset
            ? element.VerticalSourceEndOffset - element.VerticalSourceStartOffset
            : 1;
        var progress = Math.Clamp((vertical - element.VerticalSourceStartOffset) / verticalRange, 0, 1);
        child.RenderTransform = new TranslateTransform(element.HorizontalShift * progress, element.VerticalShift * progress);
    }

    internal void ReleaseSource()
    {
        if (_source is not null) _source.ScrollChanged -= OnScrollChanged;
        _source = null;
    }
}

public sealed record ParallaxViewElement(Element Child) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public double VerticalShift { get; init; }
    public double HorizontalShift { get; init; }
    public new UIElement? Source { get; init; }
    public double VerticalSourceStartOffset { get; init; }
    public double VerticalSourceEndOffset { get; init; }
    public override IReadOnlyList<Element> Children => [Child];
    internal override FrameworkElement Create() => new ParallaxView();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var parallax = (ParallaxView)control;
        parallax.CurrentElement = this;
        parallax.AttachSource(Source);
    }
    internal override void AfterChildren(FrameworkElement control) => (control as ParallaxView)?.AttachSource(Source);
    internal override void Release(FrameworkElement control)
    {
        if (control is ParallaxView parallax)
        {
            parallax.ReleaseSource();
            parallax.CurrentElement = null;
        }
    }
}

/// <summary>Two view semantic zoom host. Ctrl+mouse-wheel or <see cref="ToggleView"/> switches views.</summary>
public class SemanticZoom : Grid
{
    internal SemanticZoomElement? CurrentElement { get; set; }
    public bool IsZoomedOut { get; internal set; }
    public void ToggleView()
    {
        IsZoomedOut = !IsZoomedOut;
        ApplyVisibility();
    }
    internal void ApplyVisibility()
    {
        for (var i = 0; i < Children.Count; i++)
            Children[i].Visibility = i == (IsZoomedOut ? 1 : 0) ? Visibility.Visible : Visibility.Collapsed;
    }
}

public sealed record SemanticZoomElement(Element ZoomedInView, Element ZoomedOutView) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public override IReadOnlyList<Element> Children => [ZoomedInView.WithKey("semantic-in"), ZoomedOutView.WithKey("semantic-out")];
    internal override FrameworkElement Create() => new SemanticZoom();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var zoom = (SemanticZoom)control;
        zoom.CurrentElement = this;
        if (previous is SemanticZoomElement old && old.Equals(this)) return;
        zoom.IsZoomedOut = false;
    }
    internal override void AfterChildren(FrameworkElement control) => (control as SemanticZoom)?.ApplyVisibility();
    internal override void Release(FrameworkElement control)
    {
        if (control is SemanticZoom zoom) zoom.CurrentElement = null;
    }
}

/// <summary>Pull-to-refresh host. It listens to wheel gestures and exposes RequestRefresh for programmatic use.</summary>
public class RefreshContainer : Border
{
    internal RefreshContainerElement? CurrentElement { get; set; }
    private double _gestureDistance;
    public RefreshPullDirection PullDirection { get; internal set; }

    internal RefreshContainer()
    {
        PreviewMouseWheel += OnMouseWheel;
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs args)
    {
        var direction = PullDirection switch
        {
            RefreshPullDirection.TopToBottom => args.Delta > 0,
            RefreshPullDirection.BottomToTop => args.Delta < 0,
            RefreshPullDirection.LeftToRight => args.Delta > 0,
            _ => args.Delta < 0,
        };
        if (!direction) return;
        _gestureDistance += Math.Abs(args.Delta);
        if (_gestureDistance >= 120)
        {
            _gestureDistance = 0;
            RequestRefresh();
        }
    }

    public void RequestRefresh()
    {
        _gestureDistance = 0;
        CurrentElement?.OnRefreshRequested?.Invoke();
    }

    internal void ResetGesture() => _gestureDistance = 0;
}

public sealed record RefreshContainerElement(Element Content) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Action? OnRefreshRequested { get; init; }
    public RefreshPullDirection PullDirection { get; init; } = RefreshPullDirection.TopToBottom;
    public override IReadOnlyList<Element> Children => [Content.WithKey("refresh-content")];
    internal override FrameworkElement Create() => new RefreshContainer();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var refresh = (RefreshContainer)control;
        refresh.CurrentElement = this;
        refresh.PullDirection = PullDirection;
    }
    internal override void Release(FrameworkElement control)
    {
        if (control is RefreshContainer refresh)
        {
            refresh.CurrentElement = null;
            refresh.ResetGesture();
        }
    }
}

/// <summary>Swipeable content with real drag reveal and action buttons.</summary>
public class SwipeControl : Grid
{
    internal SwipeControlElement? CurrentElement { get; set; }
    private Point _dragStart;
    private bool _dragging;
    private StackPanel? _leftOverlay;
    private StackPanel? _rightOverlay;
    private readonly List<(Button Button, RoutedEventHandler Handler)> _overlayHandlers = [];

    internal SwipeControl()
    {
        Background = Brushes.Transparent;
        PreviewMouseLeftButtonDown += OnMouseDown;
        PreviewMouseMove += OnMouseMove;
        PreviewMouseLeftButtonUp += OnMouseUp;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(this);
        _dragging = true;
        CaptureMouse();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || e.LeftButton != MouseButtonState.Pressed) return;
        var delta = e.GetPosition(this).X - _dragStart.X;
        if (Math.Abs(delta) > 36)
        {
            if (delta > 0) RevealLeft(); else RevealRight();
            _dragging = false;
            ReleaseMouseCapture();
        }
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragging) ReleaseMouseCapture();
        _dragging = false;
    }

    public void RevealLeft() => SetOverlayVisible(_leftOverlay, true);
    public void RevealRight() => SetOverlayVisible(_rightOverlay, true);
    public void Close() { SetOverlayVisible(_leftOverlay, false); SetOverlayVisible(_rightOverlay, false); }

    private static void SetOverlayVisible(StackPanel? panel, bool visible)
    {
        if (panel is not null) panel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void BuildOverlays()
    {
        ClearOverlays();
        _leftOverlay = BuildOverlay(CurrentElement?.LeftItems, HorizontalAlignment.Left);
        _rightOverlay = BuildOverlay(CurrentElement?.RightItems, HorizontalAlignment.Right);
        if (_leftOverlay is not null) Children.Add(_leftOverlay);
        if (_rightOverlay is not null) Children.Add(_rightOverlay);
        Close();
    }

    internal void ClearOverlays()
    {
        foreach (var (button, handler) in _overlayHandlers)
            button.Click -= handler;
        _overlayHandlers.Clear();
        if (_leftOverlay is not null) Children.Remove(_leftOverlay);
        if (_rightOverlay is not null) Children.Remove(_rightOverlay);
        _leftOverlay = null;
        _rightOverlay = null;
    }

    private StackPanel? BuildOverlay(IReadOnlyList<SwipeItemData>? items, HorizontalAlignment alignment)
    {
        if (items is null || items.Count == 0) return null;
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = alignment, Visibility = Visibility.Collapsed };
        foreach (var item in items)
        {
            var button = new Button { Content = item.Text, Background = item.Background, Foreground = item.Foreground, Margin = new Thickness(1), Padding = new Thickness(10, 6, 10, 6) };
            if (item.IconSource is { } source)
            {
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new Image { Source = source.Image, Width = 16, Height = 16, Stretch = Stretch.Uniform });
                content.Children.Add(new TextBlock { Text = item.Text, Margin = new Thickness(4, 0, 0, 0) });
                button.Content = content;
                System.Windows.Automation.AutomationProperties.SetName(button, item.Text);
            }
            RoutedEventHandler handler = (_, _) =>
            {
                item.OnInvoked?.Invoke();
                if (item.BehaviorOnInvoked is SwipeBehaviorOnInvoked.Auto or SwipeBehaviorOnInvoked.Close)
                    Close();
            };
            button.Click += handler;
            _overlayHandlers.Add((button, handler));
            panel.Children.Add(button);
        }
        return panel;
    }
}

public sealed record SwipeControlElement(Element Content) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public SwipeItemData[] LeftItems { get; init; } = [];
    public SwipeItemData[] RightItems { get; init; } = [];
    public SwipeMode LeftItemsMode { get; init; } = SwipeMode.Reveal;
    public SwipeMode RightItemsMode { get; init; } = SwipeMode.Reveal;
    public override IReadOnlyList<Element> Children => [Content.WithKey("swipe-content")];
    internal override FrameworkElement Create() => new SwipeControl();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var swipe = (SwipeControl)control;
        swipe.CurrentElement = this;
    }
    internal override void AfterChildren(FrameworkElement control) => (control as SwipeControl)?.BuildOverlays();
    internal override void Release(FrameworkElement control)
    {
        if (control is SwipeControl swipe)
        {
            swipe.Close();
            swipe.ClearOverlays();
            swipe.CurrentElement = null;
        }
    }
}

public static partial class Factories
{
    public static RelativePanelElement RelativePanel(params Element?[] children) => new(KeepElements(children));
    public static ParallaxViewElement ParallaxView(Element child, double verticalShift = 0, double horizontalShift = 0) =>
        new(child) { VerticalShift = verticalShift, HorizontalShift = horizontalShift };
    public static SemanticZoomElement SemanticZoom(Element zoomedInView, Element zoomedOutView) => new(zoomedInView, zoomedOutView);
    public static RefreshContainerElement RefreshContainer(Element content, Action? onRefreshRequested = null) => new(content) { OnRefreshRequested = onRefreshRequested };
    public static SwipeControlElement SwipeControl(Element content, SwipeItemData[]? leftItems = null, SwipeItemData[]? rightItems = null) =>
        new(content) { LeftItems = leftItems ?? [], RightItems = rightItems ?? [] };
    public static SwipeItemData SwipeItem(string text, Action? onInvoked = null, Brush? background = null, Brush? foreground = null) =>
        new(text, onInvoked, null, background, foreground);
}

public static partial class ElementExtensions
{
    public static T RelativePanel<T>(this T element,
        string name,
        string? rightOf = null,
        string? below = null,
        string? leftOf = null,
        string? above = null,
        string? alignLeftWith = null,
        string? alignRightWith = null,
        string? alignTopWith = null,
        string? alignBottomWith = null,
        string? alignHorizontalCenterWith = null,
        string? alignVerticalCenterWith = null,
        bool alignLeftWithPanel = false,
        bool alignRightWithPanel = false,
        bool alignTopWithPanel = false,
        bool alignBottomWithPanel = false,
        bool alignHorizontalCenterWithPanel = false,
        bool alignVerticalCenterWithPanel = false) where T : Element
    {
        RelativePanelAttachmentStore.Set(element, new RelativePanelAttached(name)
        {
            RightOf = rightOf,
            Below = below,
            LeftOf = leftOf,
            Above = above,
            AlignLeftWith = alignLeftWith,
            AlignRightWith = alignRightWith,
            AlignTopWith = alignTopWith,
            AlignBottomWith = alignBottomWith,
            AlignHorizontalCenterWith = alignHorizontalCenterWith,
            AlignVerticalCenterWith = alignVerticalCenterWith,
            AlignLeftWithPanel = alignLeftWithPanel,
            AlignRightWithPanel = alignRightWithPanel,
            AlignTopWithPanel = alignTopWithPanel,
            AlignBottomWithPanel = alignBottomWithPanel,
            AlignHorizontalCenterWithPanel = alignHorizontalCenterWithPanel,
            AlignVerticalCenterWithPanel = alignVerticalCenterWithPanel,
        });
        return element;
    }

    public static ParallaxViewElement Source(this ParallaxViewElement element, UIElement source) => element with { Source = source };
    public static ParallaxViewElement VerticalSourceStartOffset(this ParallaxViewElement element, double offset) => element with { VerticalSourceStartOffset = offset };
    public static ParallaxViewElement VerticalSourceEndOffset(this ParallaxViewElement element, double offset) => element with { VerticalSourceEndOffset = offset };
    public static RefreshContainerElement PullDirection(this RefreshContainerElement element, RefreshPullDirection direction) => element with { PullDirection = direction };
    public static RefreshContainerElement RefreshRequested(this RefreshContainerElement element, Action? handler) => element with { OnRefreshRequested = handler };
    public static SwipeControlElement LeftItems(this SwipeControlElement element, params SwipeItemData[] items) => element with { LeftItems = items };
    public static SwipeControlElement RightItems(this SwipeControlElement element, params SwipeItemData[] items) => element with { RightItems = items };
    public static SwipeControlElement LeftItemsMode(this SwipeControlElement element, SwipeMode mode) => element with { LeftItemsMode = mode };
    public static SwipeControlElement RightItemsMode(this SwipeControlElement element, SwipeMode mode) => element with { RightItemsMode = mode };

    public static RelativePanelElement Set(this RelativePanelElement element, Action<RelativePanel> configure) => element.ConfigureNative(c => configure((RelativePanel)c));
    public static ParallaxViewElement Set(this ParallaxViewElement element, Action<ParallaxView> configure) => element.ConfigureNative(c => configure((ParallaxView)c));
    public static SemanticZoomElement Set(this SemanticZoomElement element, Action<SemanticZoom> configure) => element.ConfigureNative(c => configure((SemanticZoom)c));
    public static RefreshContainerElement Set(this RefreshContainerElement element, Action<RefreshContainer> configure) => element.ConfigureNative(c => configure((RefreshContainer)c));
    public static SwipeControlElement Set(this SwipeControlElement element, Action<SwipeControl> configure) => element.ConfigureNative(c => configure((SwipeControl)c));
}
