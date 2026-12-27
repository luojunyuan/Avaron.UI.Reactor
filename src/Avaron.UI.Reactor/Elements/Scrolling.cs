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
    public bool ZoomEnabled { get; internal set; }
    public double HorizontalAnchorRatio { get; internal set; }
    public double VerticalAnchorRatio { get; internal set; }

    internal void SetLimits(double min, double max)
    {
        if (!double.IsFinite(min) || min <= 0 || max < min || !double.IsFinite(max))
            throw new ArgumentOutOfRangeException(nameof(min), "Zoom factors must be positive and ordered.");
        _minZoom = min;
        _maxZoom = max;
        if (ZoomEnabled) ZoomTo(ZoomFactor);
    }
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
    public static ScrollViewerElement ViewChanged(this ScrollViewerElement el, Action<ScrollViewerViewChangedEventArgs> handler) =>
        el.Listen(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((sender, e) =>
        {
            if (ReferenceEquals(sender, e.OriginalSource)) handler(new(e));
        }));
    public static ScrollViewElement ViewChanged(this ScrollViewElement el, Action handler) =>
        el.Listen(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((sender, e) =>
        {
            if (ReferenceEquals(sender, e.OriginalSource)) handler();
        }));
    private static ScrollBarVisibility Mode(bool disabled) => disabled ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
    public static ScrollViewerElement HorizontalScrollMode(this ScrollViewerElement el, ScrollMode mode) =>
        el with { HorizontalScrollBarVisibility = Mode(mode == ScrollMode.Disabled) };
    public static ScrollViewerElement VerticalScrollMode(this ScrollViewerElement el, ScrollMode mode) =>
        el with { VerticalScrollBarVisibility = Mode(mode == ScrollMode.Disabled) };
    public static ScrollViewElement HorizontalScrollMode(this ScrollViewElement el, ScrollingScrollMode mode) =>
        el.Local(ScrollViewer.HorizontalScrollBarVisibilityProperty, Mode(mode == ScrollingScrollMode.Disabled));
    public static ScrollViewElement VerticalScrollMode(this ScrollViewElement el, ScrollingScrollMode mode) =>
        el.Local(ScrollViewer.VerticalScrollBarVisibilityProperty, Mode(mode == ScrollingScrollMode.Disabled));
    public static ScrollViewElement ContentOrientation(this ScrollViewElement el, ScrollingContentOrientation orientation) =>
        el.HorizontalScrollMode(orientation is ScrollingContentOrientation.Both or ScrollingContentOrientation.Horizontal
            ? ScrollingScrollMode.Enabled : ScrollingScrollMode.Disabled)
          .VerticalScrollMode(orientation is ScrollingContentOrientation.Both or ScrollingContentOrientation.Vertical
            ? ScrollingScrollMode.Enabled : ScrollingScrollMode.Disabled);
    public static ScrollViewerElement ZoomMode(this ScrollViewerElement el, ZoomMode mode) =>
        el.ConfigureNative(c => ((ScrollView)c).ZoomEnabled = mode == Avaron.UI.Reactor.ZoomMode.Enabled);
    public static ScrollViewElement ZoomMode(this ScrollViewElement el, ScrollingZoomMode mode) =>
        el.Set(c => c.ZoomEnabled = mode == ScrollingZoomMode.Enabled);
    public static ScrollViewElement ZoomRange(this ScrollViewElement el, double min, double max) =>
        el.Set(c => c.SetLimits(min, max));
    public static ScrollViewElement AnchorRatio(this ScrollViewElement el, double horizontal, double vertical)
    {
        if (!(horizontal is >= 0 and <= 1 && vertical is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(horizontal));
        return el.Set(c => (c.HorizontalAnchorRatio, c.VerticalAnchorRatio) = (horizontal, vertical));
    }

    public static PopupElement Offset(this PopupElement el, double horizontal, double vertical) =>
        el with { HorizontalOffset = horizontal, VerticalOffset = vertical };
    public static PasswordBoxElement PasswordChar(this PasswordBoxElement el, string passwordChar) =>
        passwordChar is { Length: 1 } ? el.Local(PasswordBox.PasswordCharProperty, passwordChar[0])
            : throw new ArgumentException("WPF supports one masking character.", nameof(passwordChar));
    public static NumberBoxElement Focus(this NumberBoxElement el, FocusManager fm, string fieldName, bool autoFocus = false) =>
        el.FocusMeta(fm, fieldName, autoFocus);
    public static SliderElement SnapsTo(this SliderElement el, SliderSnapsTo snapsTo) =>
        el.Local(Slider.IsSnapToTickEnabledProperty, true).ConfigureNative(c =>
        {
            var slider = (Slider)c;
            if (snapsTo == SliderSnapsTo.StepValues) slider.TickFrequency = slider.SmallChange;
        });
}

public enum SliderSnapsTo { StepValues, Ticks }
