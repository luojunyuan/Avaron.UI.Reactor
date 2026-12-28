using System.Collections.Immutable;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public static partial class ElementExtensions
{
    public static T Provide<T, TValue>(this T el, Context<TValue> context, TValue value) where T : Element =>
        el with
        {
            ContextValues = (el.ContextValues?.ToImmutableDictionary((IEqualityComparer<ContextBase>)ReferenceEqualityComparer.Instance)
                ?? ImmutableDictionary.Create<ContextBase, object?>(ReferenceEqualityComparer.Instance)).SetItem(context, value)
        };
    internal static T Local<T>(this T el, DependencyProperty property, object? value) where T : Element =>
        el with { LocalValues = el.LocalValues.SetItem(property, value) };
    internal static T ConfigureNative<T>(this T el, Action<FrameworkElement> action) where T : Element =>
        el with { Configure = el.Configure + action };
    // Kept internal so platform-specific modifier files can map WinUI routed
    // event names to the closest WPF routed events without duplicating the
    // immutable handler bookkeeping.
    internal static T Listen<T>(this T el, RoutedEvent ev, Delegate handler) where T : Element =>
        el with { Handlers = el.Handlers.SetItem(ev, handler) };

    public static T Ref<T>(this T el, ElementRef target) where T : Element => el with { ReferenceTarget = target };
    public static T Ref<T, TElement>(this T el, ElementRef<TElement> target)
        where T : Element where TElement : FrameworkElement => el with { ReferenceTarget = target.Inner };
    public static T OnMount<T>(this T el, Action<FrameworkElement> action) where T : Element => el with { Mounted = action };
    public static T OnMountAdd<T>(this T el, Action<FrameworkElement> action) where T : Element => el with { Mounted = el.Mounted + action };
    public static T OnUnmount<T>(this T el, Action<FrameworkElement> action) where T : Element => el with { Unmounted = action };
    public static T OnUnmountAdd<T>(this T el, Action<FrameworkElement> action) where T : Element => el with { Unmounted = el.Unmounted + action };

    public static T IsEnabled<T>(this T el, bool enabled = true) where T : Element =>
        el with { Modifiers = el.Modifiers with { IsEnabled = enabled } };
    public static T IsHitTestVisible<T>(this T el, bool isHitTestVisible = true) where T : Element =>
        el with { Modifiers = el.Modifiers with { IsHitTestVisible = isHitTestVisible } };
    public static T IsTabStop<T>(this T el, bool isTabStop = true) where T : Element =>
        el with { Modifiers = el.Modifiers with { IsTabStop = isTabStop } };
    public static T TabIndex<T>(this T el, int index) where T : Element =>
        el with { Modifiers = el.Modifiers with { TabIndex = index } };
    public static T TabNavigation<T>(this T el, KeyboardNavigationMode mode) where T : Element =>
        el with { Accessibility = el.Accessibility with { TabFocusNavigation = mode } };
    public static T Opacity<T>(this T el, double opacity) where T : Element =>
        el with { Modifiers = el.Modifiers with { Opacity = opacity } };
    public static T Background<T>(this T el, Brush brush) where T : Element =>
        el with { Modifiers = el.Modifiers with { Background = brush }, ThemeBindings = el.WithoutTheme(nameof(ElementModifiers.Background)) };
    public static T Foreground<T>(this T el, Brush brush) where T : Element =>
        el with { Modifiers = el.Modifiers with { Foreground = brush }, ThemeBindings = el.WithoutTheme(nameof(ElementModifiers.Foreground)) };
    public static T FontWeight<T>(this T el, FontWeight weight) where T : Element =>
        el with { Modifiers = el.Modifiers with { FontWeight = weight } };
    public static T FontSize<T>(this T el, double size) where T : Element =>
        el with { Modifiers = el.Modifiers with { FontSize = size } };
    public static T FontFamily<T>(this T el, FontFamily family) where T : Element =>
        el with { Modifiers = el.Modifiers with { FontFamily = family } };
    public static T BorderBrush<T>(this T el, Brush brush) where T : Element =>
        el with { Modifiers = el.Modifiers with { BorderBrush = brush }, ThemeBindings = el.WithoutTheme(nameof(ElementModifiers.BorderBrush)) };
    public static T BorderThickness<T>(this T el, Thickness thickness) where T : Element =>
        el with { Modifiers = el.Modifiers with { BorderThickness = thickness } };
    public static T Padding<T>(this T el, Thickness thickness) where T : Element =>
        el with { Modifiers = el.Modifiers with { Padding = thickness } };
    public static T CornerRadius<T>(this T el, CornerRadius radius) where T : Element =>
        el with { Modifiers = el.Modifiers with { CornerRadius = radius } };
    public static T HorizontalContentAlignment<T>(this T el, HorizontalAlignment alignment) where T : Element =>
        el with { Modifiers = el.Modifiers with { HorizontalContentAlignment = alignment } };
    public static T VerticalContentAlignment<T>(this T el, VerticalAlignment alignment) where T : Element =>
        el with { Modifiers = el.Modifiers with { VerticalContentAlignment = alignment } };
    public static T AutomationId<T>(this T el, string id) where T : Element =>
        el with { Modifiers = el.Modifiers with { AutomationId = id } };
    public static T AutomationName<T>(this T el, string name) where T : Element =>
        el with { Modifiers = el.Modifiers with { AutomationName = name } };
    public static T HelpText<T>(this T el, string text) where T : Element =>
        el with { Accessibility = el.Accessibility with { HelpText = text } };
    public static T HeadingLevel<T>(this T el, AutomationHeadingLevel level) where T : Element =>
        el with { Modifiers = el.Modifiers with { HeadingLevel = level } };
    public static T LiveRegion<T>(this T el, AutomationLiveSetting mode = AutomationLiveSetting.Polite) where T : Element =>
        el with { Accessibility = el.Accessibility with { LiveSetting = mode } };
    public static T ItemStatus<T>(this T el, string status) where T : Element =>
        el with { Accessibility = el.Accessibility with { ItemStatus = status } };
    public static T Required<T>(this T el) where T : Element =>
        el with { Accessibility = el.Accessibility with { IsRequiredForForm = true } };
    public static T AccessKey<T>(this T el, string key) where T : Element =>
        el with { Modifiers = el.Modifiers with { AccessKey = key } };
    public static T ToolTip<T>(this T el, string tip) where T : Element =>
        el with { Modifiers = el.Modifiers with { ToolTip = tip, RichToolTip = null } };
    public static T ToolTipPlacement<T>(this T el, PlacementMode placement) where T : Element =>
        el with { Modifiers = el.Modifiers with { ToolTipPlacement = placement } };
    public static T TransformOrigin<T>(this T el, float x, float y) where T : Element =>
        el with { Modifiers = el.Modifiers with { TransformOrigin = new(x, y) } };

    public static T PositionInSet<T>(this T el, int position, int size) where T : Element =>
        el with { Accessibility = el.Accessibility with { PositionInSet = position, SizeOfSet = size } };
    public static T ApplyStyle<T>(this T el, string styleName) where T : Element =>
        el.ConfigureNative(c => c.SetResourceReference(FrameworkElement.StyleProperty, styleName));
    public static T CornerRadius<T>(this T el, double radius) where T : Element => el.CornerRadius(new CornerRadius(radius));
    public static T CornerRadius<T>(this T el, double topLeft, double topRight, double bottomRight, double bottomLeft) where T : Element =>
        el.CornerRadius(new CornerRadius(topLeft, topRight, bottomRight, bottomLeft));
    public static T FontFamily<T>(this T el, string family) where T : Element => el.FontFamily(new FontFamily(family));
    public static T ToolTip<T>(this T el, string tip, PlacementMode placement) where T : Element =>
        el.ToolTip(tip).ToolTipPlacement(placement);
    public static T WithBorder<T>(this T el, Brush brush, double thickness = 1) where T : Element =>
        el.BorderBrush(brush).BorderThickness(thickness);
    public static T WithBorder<T>(this T el, string color, double thickness = 1) where T : Element =>
        el.WithBorder(ParseBrush(color), thickness);

    internal static Brush ParseBrush(string color)
    {
        var brush = (Brush)new BrushConverter().ConvertFromInvariantString(color)!;
        if (brush.CanFreeze) brush.Freeze();
        return brush;
    }
    public static T Foreground<T>(this T el, string color) where T : Element => el.Foreground(ParseBrush(color));
    public static T Background<T>(this T el, string color) where T : Element => el.Background(ParseBrush(color));
    public static T BorderBrush<T>(this T el, string color) where T : Element => el.BorderBrush(ParseBrush(color));

    public static T OnSizeChanged<T>(this T el, Action<object, SizeChangedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnSizeChanged = handler } };
    public static T OnGotFocus<T>(this T el, Action<object, RoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnGotFocus = handler } };
    public static T OnLostFocus<T>(this T el, Action<object, RoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnLostFocus = handler } };
    public static T OnKeyDown<T>(this T el, Action<object, KeyRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnKeyDown = handler } };
    public static T OnKeyUp<T>(this T el, Action<object, KeyRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnKeyUp = handler } };
    public static T OnPreviewKeyDown<T>(this T el, Action<object, KeyRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPreviewKeyDown = handler } };
    public static T OnPreviewKeyUp<T>(this T el, Action<object, KeyRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPreviewKeyUp = handler } };
    public static T OnPointerPressed<T>(this T el, Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPointerPressed = handler } };
    public static T OnPointerReleased<T>(this T el, Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPointerReleased = handler } };
    public static T OnPointerEntered<T>(this T el, Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPointerEntered = handler } };
    public static T OnPointerExited<T>(this T el, Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPointerExited = handler } };
    public static T OnPointerMoved<T>(this T el, Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPointerMoved = handler } };
    public static T OnPointerWheelChanged<T>(this T el, Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPointerWheelChanged = handler } };
    public static T OnPointerCaptureLost<T>(this T el, Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnPointerCaptureLost = handler } };
    public static T OnTapped<T>(this T el, Action<object, TappedRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnTapped = handler } };
    public static T OnRightTapped<T>(this T el, Action<object, RightTappedRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnRightTapped = handler } };
    public static T OnDoubleTapped<T>(this T el, Action<object, DoubleTappedRoutedEventArgs> handler) where T : Element =>
        el with { Modifiers = el.Modifiers with { OnDoubleTapped = handler } };

    public static T OnDoubleTap<T>(this T el, Action handler) where T : Element =>
        el.OnDoubleTapped((_, _) => handler());
    public static T OnDoubleTap<T>(this T el, Action<Point> handler) where T : Element =>
        el.OnDoubleTapped((sender, args) => handler(args.GetPosition((IInputElement)sender)));

    public static TextBlockElement Set(this TextBlockElement el, Action<TextBlock> configure) =>
        el.ConfigureNative(c => configure((TextBlock)c));
    public static TextBoxElement Set(this TextBoxElement el, Action<TextBox> configure) =>
        el.ConfigureNative(c => configure((TextBox)c));
    public static CheckBoxElement Set(this CheckBoxElement el, Action<CheckBox> configure) =>
        el.ConfigureNative(c => configure((CheckBox)c));
    public static GridElement Set(this GridElement el, Action<Grid> configure) =>
        el.ConfigureNative(c => configure((Grid)c));
    public static BorderElement Set(this BorderElement el, Action<Border> configure) =>
        el.ConfigureNative(c => configure((Border)c));
    public static ScrollViewerElement Set(this ScrollViewerElement el, Action<ScrollViewer> configure) =>
        el.ConfigureNative(c => configure((ScrollViewer)c));
    public static SliderElement Set(this SliderElement el, Action<Slider> configure) =>
        el.ConfigureNative(c => configure((Slider)c));
    public static ButtonElement Set(this ButtonElement el, Action<Button> configure) =>
        el.ConfigureNative(c => configure((Button)c));
    public static StackElement Set(this StackElement el, Action<StackPanel> configure) =>
        el.ConfigureNative(c => configure((StackPanel)c));
    public static ProgressElement Set(this ProgressElement el, Action<ProgressBar> configure) =>
        el.ConfigureNative(c => configure((ProgressBar)c));
}
