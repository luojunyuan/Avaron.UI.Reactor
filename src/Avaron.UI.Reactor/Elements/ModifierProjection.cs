using System.Collections.Immutable;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Avaron.UI.Reactor.Input;

namespace Avaron.UI.Reactor;

public static partial class ElementExtensions
{
    internal static IReadOnlyDictionary<string, ThemeRef> WithTheme(this Element el, string name, ThemeRef value) =>
        (el.ThemeBindings?.ToImmutableDictionary() ?? ImmutableDictionary<string, ThemeRef>.Empty).SetItem(name, value);

    internal static IReadOnlyDictionary<string, ThemeRef>? WithoutTheme(this Element el, string name) =>
        el.ThemeBindings?.ToImmutableDictionary().Remove(name);

    // Project a description once per patch. Both object initializers and the fluent API
    // use the same fields, and the previous projection owns the delegates to detach.
    internal static Element ResolveModifiers(Element element)
    {
        var m = element.Modifiers;
        var values = element.LocalValues;
        var handlers = element.Handlers;
        void Set(DependencyProperty property, object value) => values = values.SetItem(property, value);
        void Listen(RoutedEvent ev, Delegate callback) =>
            handlers = handlers.SetItem(ev, Delegate.Combine(handlers.GetValueOrDefault(ev), callback)!);

        if (m.IsEnabled is not null) Set(UIElement.IsEnabledProperty, m.IsEnabled);
        if (m.IsHitTestVisible is not null) Set(UIElement.IsHitTestVisibleProperty, m.IsHitTestVisible);
        if (m.IsTabStop is not null) Set(KeyboardNavigation.IsTabStopProperty, m.IsTabStop);
        if (m.TabIndex is not null) Set(KeyboardNavigation.TabIndexProperty, m.TabIndex);
        if (m.Opacity is not null) Set(UIElement.OpacityProperty, m.Opacity);
        if (m.Background is not null) Set(Control.BackgroundProperty, m.Background);
        else if (element.ThemeBindings?.TryGetValue(nameof(m.Background), out var backgroundTheme) == true)
            Set(Control.BackgroundProperty, backgroundTheme);
        if (m.Foreground is not null) Set(TextElement.ForegroundProperty, m.Foreground);
        else if (element.ThemeBindings?.TryGetValue(nameof(m.Foreground), out var foregroundTheme) == true)
            Set(TextElement.ForegroundProperty, foregroundTheme);
        if (m.FontWeight is not null) Set(TextElement.FontWeightProperty, m.FontWeight);
        if (m.FontSize is not null) Set(TextElement.FontSizeProperty, m.FontSize);
        if (m.FontFamily is not null) Set(TextElement.FontFamilyProperty, m.FontFamily);
        if (m.BorderBrush is not null) Set(Control.BorderBrushProperty, m.BorderBrush);
        else if (element.ThemeBindings?.TryGetValue(nameof(m.BorderBrush), out var borderbrushTheme) == true)
            Set(Control.BorderBrushProperty, borderbrushTheme);
        if (m.BorderThickness is not null) Set(Control.BorderThicknessProperty, m.BorderThickness);
        if (m.Padding is not null) Set(Control.PaddingProperty, m.Padding);
        if (m.CornerRadius is not null) Set(Border.CornerRadiusProperty, m.CornerRadius);
        if (m.HorizontalContentAlignment is not null) Set(Control.HorizontalContentAlignmentProperty, m.HorizontalContentAlignment);
        if (m.VerticalContentAlignment is not null) Set(Control.VerticalContentAlignmentProperty, m.VerticalContentAlignment);
        if (m.AutomationId is not null) Set(AutomationProperties.AutomationIdProperty, m.AutomationId);
        if (m.AutomationName is not null) Set(AutomationProperties.NameProperty, m.AutomationName);
        if (m.AccessKey is not null) Set(AutomationProperties.AccessKeyProperty, m.AccessKey);
        if (m.ToolTip is not null) Set(ToolTipService.ToolTipProperty, m.ToolTip);
        if (m.ToolTipPlacement is not null) Set(ToolTipService.PlacementProperty, m.ToolTipPlacement);
        if (m.TransformOrigin is { } origin) Set(UIElement.RenderTransformOriginProperty, new Point(origin.X, origin.Y));
        if (m.HeadingLevel is not null) Set(AutomationProperties.HeadingLevelProperty, m.HeadingLevel);
        if (m.IsDragRegion is not null) Set(WpfModifierProperties.IsDragRegionProperty, m.IsDragRegion);
        if (m.BorderInlineStart is not null) Set(WpfModifierProperties.BorderInlineStartProperty, m.BorderInlineStart);
        if (m.MarginInlineStart is not null) Set(WpfModifierProperties.MarginInlineStartProperty, m.MarginInlineStart);
        if (m.MarginInlineEnd is not null) Set(WpfModifierProperties.MarginInlineEndProperty, m.MarginInlineEnd);
        if (m.PaddingInlineStart is not null) Set(WpfModifierProperties.PaddingInlineStartProperty, m.PaddingInlineStart);
        if (m.PaddingInlineEnd is not null) Set(WpfModifierProperties.PaddingInlineEndProperty, m.PaddingInlineEnd);
        if (m.Accessibility is { } a11y)
        {
            if (a11y.LiveSetting is not null) Set(AutomationProperties.LiveSettingProperty, a11y.LiveSetting);
            if (a11y.TabFocusNavigation is not null) Set(KeyboardNavigation.TabNavigationProperty, a11y.TabFocusNavigation);
            if (a11y.IsRequiredForForm is not null) Set(AutomationProperties.IsRequiredForFormProperty, a11y.IsRequiredForForm);
            if (a11y.PositionInSet is not null) Set(AutomationProperties.PositionInSetProperty, a11y.PositionInSet);
            if (a11y.SizeOfSet is not null) Set(AutomationProperties.SizeOfSetProperty, a11y.SizeOfSet);
            if (a11y.HelpText is not null) Set(AutomationProperties.HelpTextProperty, a11y.HelpText);
            if (a11y.ItemStatus is not null) Set(AutomationProperties.ItemStatusProperty, a11y.ItemStatus);
        }
        if (element.ImplicitTransitions?.Background is { } background)
            Set(WpfModifierProperties.BackgroundTransitionDurationProperty, background.Duration);
        if (element.ThemeTransitions?.ItemContainer is { } items)
            Set(WpfModifierProperties.ItemContainerTransitionsProperty, new TransitionCollection(items));

        if (m.OnSizeChanged is { } OnSizeChanged) Listen(FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler(OnSizeChanged.Invoke));
        if (m.OnGotFocus is { } OnGotFocus) Listen(UIElement.GotFocusEvent, new RoutedEventHandler(OnGotFocus.Invoke));
        if (m.OnLostFocus is { } OnLostFocus) Listen(UIElement.LostFocusEvent, new RoutedEventHandler(OnLostFocus.Invoke));
        if (m.OnKeyDown is { } OnKeyDown) Listen(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown.Invoke));
        if (m.OnKeyUp is { } OnKeyUp) Listen(UIElement.KeyUpEvent, new KeyEventHandler(OnKeyUp.Invoke));
        if (m.OnPreviewKeyDown is { } OnPreviewKeyDown) Listen(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnPreviewKeyDown.Invoke));
        if (m.OnPreviewKeyUp is { } OnPreviewKeyUp) Listen(UIElement.PreviewKeyUpEvent, new KeyEventHandler(OnPreviewKeyUp.Invoke));
        if (m.OnPointerPressed is { } OnPointerPressed) Listen(UIElement.MouseDownEvent, new MouseButtonEventHandler(OnPointerPressed.Invoke));
        if (m.OnPointerReleased is { } OnPointerReleased) Listen(UIElement.MouseUpEvent, new MouseButtonEventHandler(OnPointerReleased.Invoke));
        if (m.OnPointerEntered is { } OnPointerEntered) Listen(UIElement.MouseEnterEvent, new MouseEventHandler(OnPointerEntered.Invoke));
        if (m.OnPointerExited is { } OnPointerExited) Listen(UIElement.MouseLeaveEvent, new MouseEventHandler(OnPointerExited.Invoke));
        if (m.OnPointerMoved is { } OnPointerMoved) Listen(UIElement.MouseMoveEvent, new MouseEventHandler(OnPointerMoved.Invoke));
        if (m.OnPointerWheelChanged is { } OnPointerWheelChanged) Listen(UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnPointerWheelChanged.Invoke));
        if (m.OnPointerCaptureLost is { } OnPointerCaptureLost) Listen(UIElement.LostMouseCaptureEvent, new MouseEventHandler(OnPointerCaptureLost.Invoke));
        if (m.OnTapped is { } OnTapped) Listen(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnTapped.Invoke));
        if (m.OnRightTapped is { } OnRightTapped) Listen(UIElement.MouseRightButtonUpEvent, new MouseButtonEventHandler(OnRightTapped.Invoke));
        if (m.OnDoubleTapped is { } OnDoubleTapped) Listen(Control.MouseDoubleClickEvent, new MouseButtonEventHandler(OnDoubleTapped.Invoke));
        if (m.OnPointerCanceled is { } canceled)
            Listen(UIElement.LostMouseCaptureEvent, new MouseEventHandler((sender, args) => canceled(sender, new(args))));
        if (m.OnCharacterReceived is { } character)
            Listen(TextCompositionManager.TextInputEvent, new TextCompositionEventHandler((sender, args) => character((UIElement)sender, new(args.Text))));
        if (m.OnAccessKeyDisplayRequested is { } access)
            Listen(AccessKeyManager.AccessKeyPressedEvent, new AccessKeyPressedEventHandler((sender, args) => access((UIElement)sender, new(args))));
        if (m.OnHolding is { } holding)
            Listen(UIElement.MouseDownEvent, new MouseButtonEventHandler((sender, args) => holding(sender, new(args))));

        if (values != element.LocalValues || handlers != element.Handlers)
            element = element with { LocalValues = values, Handlers = handlers };
        if (element.ResourceOverrides is { } resources)
            element = element with
            {
                Configure = element.Configure + (control => ApplyResources(control, resources, m.RequestedTheme ?? ElementTheme.Default)),
                OnRemoved = element.OnRemoved.SetItem(ResourceStates, ClearResources)
            };
        if (m.RichToolTip is { } tooltip)
            element = element with
            {
                Configure = element.Configure + (control => ApplyToolTip(control, tooltip, m.ToolTipPlacement)),
                OnRemoved = element.OnRemoved.SetItem(ToolTipStates, ClearToolTip)
            };
        if (m.ToolTipPlacementTargetRef is { } target)
            element = BindToolTipTarget(element, target);
        if (m.XYFocusKeyboardNavigation is { } navigation)
            element = BindFocusNavigation(element, navigation);
        if (m.XYFocusUpRef is { } up)
            element = SetXYFocus(element, up, XYFocus.SetUp, XYFocus.ClearUp, XyFocusUpReferenceSlot);
        if (m.XYFocusDownRef is { } down)
            element = SetXYFocus(element, down, XYFocus.SetDown, XYFocus.ClearDown, XyFocusDownReferenceSlot);
        if (m.XYFocusLeftRef is { } left)
            element = SetXYFocus(element, left, XYFocus.SetLeft, XYFocus.ClearLeft, XyFocusLeftReferenceSlot);
        if (m.XYFocusRightRef is { } right)
            element = SetXYFocus(element, right, XYFocus.SetRight, XYFocus.ClearRight, XyFocusRightReferenceSlot);
        return element;
    }
}
