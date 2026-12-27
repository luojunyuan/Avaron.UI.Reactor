using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public enum ScrollMode { Disabled, Enabled, Auto }
public enum ZoomMode { Disabled, Enabled }
public enum ScrollingScrollMode { Enabled, Disabled, Auto }
public enum ScrollingZoomMode { Disabled, Enabled }
public enum ScrollingContentOrientation { Vertical, Horizontal, None, Both }
public enum ScrollingScrollBarVisibility { Auto, Hidden, Visible }
public sealed class ScrollViewerViewChangedEventArgs(ScrollChangedEventArgs native) : EventArgs
{
    public bool IsIntermediate => false;
    public ScrollChangedEventArgs NativeEvent { get; } = native;
}

public class ScrollView : ScrollViewer
{
    private readonly ScaleTransform _transform = new();
    private double _minZoom = .1, _maxZoom = 10;
    public double ZoomFactor => _transform.ScaleX;
    public double MinZoomFactor => _minZoom;
    public double MaxZoomFactor => _maxZoom;
    public bool ZoomEnabled { get; internal set; }
    public double HorizontalAnchorRatio { get; internal set; }
    public double VerticalAnchorRatio { get; internal set; }
    public ScrollingContentOrientation ContentOrientation { get; internal set; } = ScrollingContentOrientation.Vertical;

    internal void SetLimits(double min, double max)
    {
        if (!double.IsFinite(min) || min <= 0)
            throw new ArgumentOutOfRangeException(nameof(min), "Zoom factors must be positive and finite.");
        if (!double.IsFinite(max) || max < min)
            throw new ArgumentOutOfRangeException(nameof(max), "The maximum zoom factor must be finite and at least the minimum.");
        _minZoom = min;
        _maxZoom = max;
        if (ZoomEnabled) ZoomTo(ZoomFactor);
    }

    internal void ApplyElement(ScrollViewElement element)
    {
        ContentOrientation = element.ContentOrientation;
        HorizontalAnchorRatio = ValidateAnchor(element.HorizontalAnchorRatio, nameof(element.HorizontalAnchorRatio));
        VerticalAnchorRatio = ValidateAnchor(element.VerticalAnchorRatio, nameof(element.VerticalAnchorRatio));
        ZoomEnabled = element.ZoomMode == ScrollingZoomMode.Enabled;
        SetLimits(element.MinZoomFactor, element.MaxZoomFactor);

        var horizontalMode = element.HorizontalScrollMode;
        var verticalMode = element.VerticalScrollMode;
        switch (element.ContentOrientation)
        {
            case ScrollingContentOrientation.Vertical when horizontalMode == ScrollingScrollMode.Auto:
                horizontalMode = ScrollingScrollMode.Disabled;
                break;
            case ScrollingContentOrientation.Horizontal when verticalMode == ScrollingScrollMode.Auto:
                verticalMode = ScrollingScrollMode.Disabled;
                break;
            case ScrollingContentOrientation.None:
                horizontalMode = ScrollingScrollMode.Disabled;
                verticalMode = ScrollingScrollMode.Disabled;
                break;
        }

        HorizontalScrollBarVisibility = ToScrollBarVisibility(element.HorizontalScrollBarVisibility, horizontalMode);
        VerticalScrollBarVisibility = ToScrollBarVisibility(element.VerticalScrollBarVisibility, verticalMode);
    }

    internal void ApplyElement(ScrollViewerElement element)
    {
        HorizontalAnchorRatio = 0;
        VerticalAnchorRatio = 0;
        ZoomEnabled = element.ZoomMode == Avaron.UI.Reactor.ZoomMode.Enabled;

        var horizontalMode = element.HorizontalScrollMode;
        var verticalMode = element.VerticalScrollMode;
        if (element.Orientation == Orientation.Vertical && horizontalMode == ScrollMode.Auto)
            horizontalMode = ScrollMode.Disabled;
        else if (element.Orientation == Orientation.Horizontal && verticalMode == ScrollMode.Auto)
            verticalMode = ScrollMode.Disabled;

        HorizontalScrollBarVisibility = ToScrollBarVisibility(element.HorizontalScrollBarVisibility, horizontalMode);
        VerticalScrollBarVisibility = ToScrollBarVisibility(element.VerticalScrollBarVisibility, verticalMode);
    }

    private static double ValidateAnchor(double value, string name)
    {
        if (!double.IsFinite(value) || value is < 0 or > 1)
            throw new ArgumentOutOfRangeException(name, "Anchor ratios must be finite values between zero and one.");
        return value;
    }

    private static ScrollBarVisibility ToScrollBarVisibility(
        ScrollingScrollBarVisibility visibility, ScrollingScrollMode mode)
    {
        if (mode == ScrollingScrollMode.Disabled) return ScrollBarVisibility.Disabled;
        return visibility switch
        {
            ScrollingScrollBarVisibility.Hidden => ScrollBarVisibility.Hidden,
            ScrollingScrollBarVisibility.Visible => ScrollBarVisibility.Visible,
            _ => ScrollBarVisibility.Auto,
        };
    }

    private static ScrollBarVisibility ToScrollBarVisibility(ScrollBarVisibility visibility, ScrollMode mode) =>
        mode == ScrollMode.Disabled ? ScrollBarVisibility.Disabled : visibility;
    public void ZoomTo(double factor)
    {
        if (!double.IsFinite(factor)) throw new ArgumentOutOfRangeException(nameof(factor));
        double old = ZoomFactor;
        var next = Math.Clamp(factor, _minZoom, _maxZoom);
        if (old == next || Content is not FrameworkElement child) return;
        var anchorX = ViewportWidth * HorizontalAnchorRatio;
        var anchorY = ViewportHeight * VerticalAnchorRatio;
        var left = (HorizontalOffset + anchorX) * next / old - anchorX;
        var top = (VerticalOffset + anchorY) * next / old - anchorY;
        _transform.ScaleX = _transform.ScaleY = next;
        child.LayoutTransform = _transform;
        ScrollToHorizontalOffset(left);
        ScrollToVerticalOffset(top);
    }
    protected override void OnContentChanged(object oldContent, object newContent)
    {
        if (oldContent is FrameworkElement old && old.LayoutTransform == _transform)
            old.ClearValue(LayoutTransformProperty);
        base.OnContentChanged(oldContent, newContent);
        if (newContent is FrameworkElement child && _transform != null && ZoomFactor != 1)
            child.LayoutTransform = _transform;
    }
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (ZoomEnabled && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ZoomTo(ZoomFactor * Math.Pow(1.1, e.Delta / 120d));
            e.Handled = true;
        }
        else base.OnPreviewMouseWheel(e);
    }
}

public static partial class ElementExtensions
{
    public static ScrollViewElement Set(this ScrollViewElement el, Action<ScrollView> configure) =>
        el.ConfigureNative(c => configure((ScrollView)c));
    public static ScrollViewerElement ViewChanged(this ScrollViewerElement el, Action<ScrollViewerViewChangedEventArgs>? handler) =>
        el with { OnViewChanged = handler };
    public static ScrollViewElement ViewChanged(this ScrollViewElement el, Action? handler) =>
        el with { OnViewChanged = handler };
    public static ScrollViewerElement HorizontalScrollMode(this ScrollViewerElement el, ScrollMode mode) =>
        el with { HorizontalScrollMode = mode };
    public static ScrollViewerElement VerticalScrollMode(this ScrollViewerElement el, ScrollMode mode) =>
        el with { VerticalScrollMode = mode };
    public static ScrollViewElement HorizontalScrollMode(this ScrollViewElement el, ScrollingScrollMode mode) =>
        el with { HorizontalScrollMode = mode };
    public static ScrollViewElement VerticalScrollMode(this ScrollViewElement el, ScrollingScrollMode mode) =>
        el with { VerticalScrollMode = mode };
    public static ScrollViewElement ContentOrientation(this ScrollViewElement el, ScrollingContentOrientation orientation) =>
        el with { ContentOrientation = orientation };
    public static ScrollViewerElement ZoomMode(this ScrollViewerElement el, ZoomMode mode) =>
        el with { ZoomMode = mode };
    public static ScrollViewElement ZoomMode(this ScrollViewElement el, ScrollingZoomMode mode) =>
        el with { ZoomMode = mode };
    public static ScrollViewElement ZoomRange(this ScrollViewElement el, double min, double max) =>
        el with { MinZoomFactor = min, MaxZoomFactor = max };
    public static ScrollViewElement AnchorRatio(this ScrollViewElement el, double horizontal, double vertical)
    {
        if (!(horizontal is >= 0 and <= 1 && vertical is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(horizontal));
        return el with { HorizontalAnchorRatio = horizontal, VerticalAnchorRatio = vertical };
    }

    public static PopupElement Offset(this PopupElement el, double horizontal, double vertical) =>
        el with { HorizontalOffset = horizontal, VerticalOffset = vertical };
    public static PasswordBoxElement PasswordChar(this PasswordBoxElement el, string passwordChar) =>
        passwordChar is { Length: 1 } ? el.Local(PasswordBox.PasswordCharProperty, passwordChar[0])
            : throw new ArgumentException("WPF supports one masking character.", nameof(passwordChar));
    public static NumberBoxElement Focus(this NumberBoxElement el, FocusManager fm, string fieldName, bool autoFocus = false) =>
        el.FocusMeta(fm, fieldName, autoFocus);
    public static SliderElement SnapsTo(this SliderElement el, SliderSnapsTo snapsTo) =>
        el with { SnapsTo = snapsTo };
}

public enum SliderSnapsTo { StepValues, Ticks }
