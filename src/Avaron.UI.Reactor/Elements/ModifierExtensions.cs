using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Avaron.UI.Reactor.Animation;

namespace Avaron.UI.Reactor;

/// <summary>Preview.19 modifier surface mapped to WPF attached properties and events.</summary>
public static partial class ElementExtensions
{
    public static AutoSuggestElement<T> Selected<T>(this AutoSuggestElement<T> element, Action<T> handler) =>
        element with { OnSelected = handler ?? throw new ArgumentNullException(nameof(handler)) };

    public static ButtonElement IsDisabledFocusable(this ButtonElement element, bool disabled = true) =>
        // WinUI's IsDisabledFocusable controls whether a disabled button keeps
        // its tab stop.  WPF uses IsTabStop for the same decision.
        // An enabled button remains in the tab order regardless of this
        // disabled-only modifier. A disabled button is tab reachable only
        // when the modifier is requested.
        element.Local(KeyboardNavigation.IsTabStopProperty, disabled || element.IsEnabled);

    public static GridElement BackgroundTransition(this GridElement element, TimeSpan? duration = null) =>
        element.Local(WpfModifierProperties.BackgroundTransitionDurationProperty, duration ?? TimeSpan.FromMilliseconds(300));

    public static StackElement BackgroundTransition(this StackElement element, TimeSpan? duration = null) =>
        element.Local(WpfModifierProperties.BackgroundTransitionDurationProperty, duration ?? TimeSpan.FromMilliseconds(300));

    public static ExpanderElement ContentTransitions(this ExpanderElement element, TransitionCollection transitions) =>
        element with { ContentTransitions = transitions ?? throw new ArgumentNullException(nameof(transitions)) };

    public static ExpanderElement HeaderContent(this ExpanderElement element, Element header) =>
        element with { HeaderElement = header ?? throw new ArgumentNullException(nameof(header)) };

    public static ImageElement NineGrid(this ImageElement element, Thickness nineGrid) =>
        element.Local(WpfModifierProperties.NineGridProperty, nineGrid);

    public static NumberBoxElement NumberFormatter(this NumberBoxElement element, INumberFormatter2 formatter) =>
        element.Local(WpfModifierProperties.NumberFormatterProperty, formatter);

    public static PasswordBoxElement PasswordRevealMode(this PasswordBoxElement element, PasswordRevealMode mode) =>
        element.Local(WpfModifierProperties.PasswordRevealModeProperty, mode);

    public static RichTextBlockElement CharacterSpacing(this RichTextBlockElement element, int spacing) =>
        element.Local(WpfModifierProperties.CharacterSpacingProperty, spacing);

    public static RichTextBlockElement IsColorFontEnabled(this RichTextBlockElement element, bool enabled = true) =>
        element.Local(WpfModifierProperties.IsColorFontEnabledProperty, enabled);

    public static RichTextBlockElement IsTextScaleFactorEnabled(this RichTextBlockElement element, bool enabled = true) =>
        element.Local(WpfModifierProperties.IsTextScaleFactorEnabledProperty, enabled);

    public static RichTextBlockElement MaxLines(this RichTextBlockElement element, int maxLines) =>
        element.Local(WpfModifierProperties.MaxLinesProperty, maxLines);

    public static RichTextBlockElement OpticalMarginAlignment(this RichTextBlockElement element, OpticalMarginAlignment alignment) =>
        element.Local(WpfModifierProperties.OpticalMarginAlignmentProperty, alignment);

    public static RichTextBlockElement TextLineBounds(this RichTextBlockElement element, TextLineBounds bounds) =>
        element.Local(WpfModifierProperties.TextLineBoundsProperty, bounds);

    public static RichTextBlockElement TextReadingOrder(this RichTextBlockElement element, TextReadingOrder order) =>
        element.Local(WpfModifierProperties.TextReadingOrderProperty, order);

    public static TextBlockElement CharacterSpacing(this TextBlockElement element, int spacing) =>
        element.Local(WpfModifierProperties.CharacterSpacingProperty, spacing);

    public static TextBlockElement IsTextSelectionEnabled(this TextBlockElement element, bool enabled = true) =>
        element.Local(WpfModifierProperties.IsTextSelectionEnabledProperty, enabled);

    public static TextBlockElement MaxLines(this TextBlockElement element, int maxLines) =>
        element.Local(WpfModifierProperties.MaxLinesProperty, maxLines);

    public static T AccessibilityHidden<T>(this T element) where T : Element =>
        element with { Accessibility = element.Accessibility with { AccessibilityView = global::Avaron.UI.Reactor.AccessibilityView.Raw } };

    public static T AccessibilityView<T>(this T element, AccessibilityView view) where T : Element =>
        element with { Accessibility = element.Accessibility with { AccessibilityView = view } };

    public static T FullDescription<T>(this T element, string desc) where T : Element =>
        element with { Accessibility = element.Accessibility with { FullDescription = desc } };

    public static T HierarchyLevel<T>(this T element, int level) where T : Element =>
        element with { Accessibility = element.Accessibility with { Level = level } };

    public static T Landmark<T>(this T element, AutomationLandmarkType type) where T : Element =>
        element with { Accessibility = element.Accessibility with { LandmarkType = type } };

    public static T LabeledBy<T>(this T element, string labelAutomationId) where T : Element =>
        element with { Accessibility = element.Accessibility with { LabeledBy = labelAutomationId } };

    public static T LabeledBy<T>(this T element, ElementRef target) where T : Element =>
        element with { Accessibility = element.Accessibility with { LabeledByRef = target } };

    public static T DescribedBy<T>(this T element, params ElementRef[] targets) where T : Element =>
        element with { Accessibility = element.Accessibility with { DescribedByRefs = targets ?? [] } };

    public static T FlowsTo<T>(this T element, params ElementRef[] targets) where T : Element =>
        element with { Accessibility = element.Accessibility with { FlowsToRefs = targets ?? [] } };

    public static T FlowsFrom<T>(this T element, params ElementRef[] targets) where T : Element =>
        element with { Accessibility = element.Accessibility with { FlowsFromRefs = targets ?? [] } };

    public static T BorderInlineStart<T>(this T element, Thickness thickness) where T : Element =>
        element.Local(WpfModifierProperties.BorderInlineStartProperty, thickness);

    public static T MarginInlineStart<T>(this T element, double value) where T : Element =>
        element.Local(WpfModifierProperties.MarginInlineStartProperty, value);

    public static T MarginInlineEnd<T>(this T element, double value) where T : Element =>
        element.Local(WpfModifierProperties.MarginInlineEndProperty, value);

    public static T PaddingInlineStart<T>(this T element, double value) where T : Element =>
        element.Local(WpfModifierProperties.PaddingInlineStartProperty, value);

    public static T PaddingInlineEnd<T>(this T element, double value) where T : Element =>
        element.Local(WpfModifierProperties.PaddingInlineEndProperty, value);

    public static T CenterAt<T>(this T element, double x, double y) where T : Element
    {
        var result = element.Canvas(x, y)
            .ConfigureNative(control => ModifierRuntime.CenterAt(control, x, y));
        return result with
        {
            OnRemoved = result.OnRemoved.SetItem(ModifierRuntime.CenterAtKey, ModifierRuntime.ClearCenterAt),
        };
    }

    public static T Drag<T>(this T element, bool enabled) where T : Element =>
        element.Local(WpfModifierProperties.DragProperty, enabled);

    public static T IsDragRegion<T>(this T element, bool? isDragRegion = true) where T : Element =>
        element.Local(WpfModifierProperties.IsDragRegionProperty, isDragRegion);

    public static T RequestedTheme<T>(this T element, ElementTheme theme) where T : Element =>
        element with { RequestedTheme = theme };

    public static T SoundMode<T>(this T element, ElementSoundMode mode) where T : Element =>
        element with { ElementSoundMode = mode };

    public static T Backdrop<T>(this T element, BackdropKind kind) where T : Element =>
        element with { Backdrop = BackdropChoice.Of(kind) };

    public static T Backdrop<T>(this T element, Func<SystemBackdrop> factory) where T : Element =>
        element with { Backdrop = BackdropChoice.Of(factory) };

    public static T ConnectedAnimation<T>(this T element, string key) where T : Element =>
        element with { ConnectedAnimationKey = key };

    public static T LayoutAnimation<T>(this T element) where T : Element =>
        element with { LayoutAnimation = new LayoutAnimationConfig() };

    public static T LayoutAnimation<T>(this T element, TimeSpan duration) where T : Element =>
        element with { LayoutAnimation = new LayoutAnimationConfig { Duration = duration } };

    public static T LayoutAnimation<T>(this T element, LayoutAnimationConfig config) where T : Element =>
        element with { LayoutAnimation = config ?? throw new ArgumentNullException(nameof(config)) };

    public static T SpringLayoutAnimation<T>(this T element, float dampingRatio = 0.6f, float period = 0.08f) where T : Element =>
        element with { LayoutAnimation = new LayoutAnimationConfig { UseSpring = true, DampingRatio = dampingRatio, Period = period } };

    public static T InteractionStates<T>(this T element,
        Func<InteractionStatesBuilder, InteractionStatesBuilder> configure, Curve? curve = null) where T : Element
    {
        ArgumentNullException.ThrowIfNull(configure);
        var config = configure(new InteractionStatesBuilder()).Build();
        return element with { InteractionStates = curve is null ? config : config with { Curve = curve } };
    }

    public static T Stagger<T>(this T element, TimeSpan delay, Curve? curve = null) where T : Element =>
        element with { StaggerConfig = new StaggerConfig(delay, curve) };

    public static T Keyframes<T>(this T element, string name, object trigger,
        Func<KeyframeBuilder, KeyframeBuilder> configure) where T : Element
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(configure);
        var entry = new KeyframeEntry(name, trigger, configure(new KeyframeBuilder()).Build());
        return element with { KeyframeAnimations = element.KeyframeAnimations is { } old ? [.. old, entry] : [entry] };
    }

    public static T ScrollLinked<T>(this T element, ScrollViewer scrollViewer,
        Func<ScrollAnimationBuilder, ScrollAnimationBuilder> configure) where T : Element
    {
        ArgumentNullException.ThrowIfNull(scrollViewer);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = configure(new ScrollAnimationBuilder());
        return element with { ScrollAnimation = new ScrollAnimationConfig(scrollViewer, builder.Build()) };
    }

    public static T WithTransitions<T>(this T element, params Transition[] transitions) where T : Element
    {
        var values = new TransitionCollection(transitions ?? []);
        var transition = values.FirstOrDefault();
        return transition is null
            ? element with { ContentTransitions = values }
            : element with
            {
                ContentTransitions = values,
                Motion = (element.Motion ?? new Motion()) with { Transition = new ElementTransition(transition) },
            };
    }

    public static T ItemContainerTransitions<T>(this T element, params Transition[] transitions) where T : Element =>
        element.Local(WpfModifierProperties.ItemContainerTransitionsProperty, new TransitionCollection(transitions ?? []));

    public static LazyHStackElement<T> SetRepeater<T>(this LazyHStackElement<T> element,
        Action<ItemsRepeater> configure) =>
        element.ConfigureNative(control => configure((ItemsRepeater)control));

    public static LazyVStackElement<T> SetRepeater<T>(this LazyVStackElement<T> element,
        Action<ItemsRepeater> configure) =>
        element.ConfigureNative(control => configure((ItemsRepeater)control));

    public static T OnAccessKeyDisplayRequested<T>(this T element, Action handler) where T : Element =>
        element.Listen(AccessKeyManager.AccessKeyPressedEvent,
            new RoutedEventHandler((sender, args) => handler()));

    public static T OnAccessKeyDisplayRequested<T>(this T element,
        Action<UIElement, AccessKeyDisplayRequestedEventArgs> handler) where T : Element =>
        element.Listen(AccessKeyManager.AccessKeyPressedEvent,
            new RoutedEventHandler((sender, args) => handler((UIElement)sender, new AccessKeyDisplayRequestedEventArgs(args))));

    public static T OnCharacterReceived<T>(this T element,
        Action<UIElement, CharacterReceivedRoutedEventArgs> handler) where T : Element =>
        element.Listen(TextCompositionManager.TextInputEvent,
            new TextCompositionEventHandler((sender, args) => handler((UIElement)sender, new CharacterReceivedRoutedEventArgs(args.Text))));

    public static T OnHolding<T>(this T element,
        Action<object, HoldingRoutedEventArgs> handler) where T : Element =>
        element.Listen(UIElement.MouseDownEvent,
            new MouseButtonEventHandler((sender, args) => handler(sender, new HoldingRoutedEventArgs(args))));

    public static T OnPointerCanceled<T>(this T element,
        Action<object, PointerRoutedEventArgs> handler) where T : Element =>
        element.Listen(UIElement.LostMouseCaptureEvent,
            new MouseEventHandler((sender, args) => handler(sender, new PointerRoutedEventArgs(args))));

    public static T WithFlyout<T>(this T element, Element flyout) where T : Element =>
        element with { AttachedFlyout = flyout ?? throw new ArgumentNullException(nameof(flyout)) };

    public static T WithContextFlyout<T>(this T element, Element contextFlyout) where T : Element =>
        element with { ContextFlyout = contextFlyout ?? throw new ArgumentNullException(nameof(contextFlyout)) };

    public static FlyoutElement OverlayInputPassThroughElement(this FlyoutElement element, Element passThrough) =>
        element with { OverlayInputPassThrough = passThrough ?? throw new ArgumentNullException(nameof(passThrough)) };
}
