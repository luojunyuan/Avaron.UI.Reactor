using System.Collections;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Avaron.UI.Reactor.Animation;

namespace Avaron.UI.Reactor;

/// <summary>Attached WPF storage for preview.19 values without native WPF peers.</summary>
public static class WpfModifierProperties
{
    private sealed class InsetState
    {
        public Thickness Margin;
        public Thickness Padding;
        public Thickness Border;
        public bool Captured;
    }

    private static readonly ConditionalWeakTable<FrameworkElement, InsetState> Insets = new();
    public static readonly DependencyProperty AccessibilityViewProperty = Register<AccessibilityView>();
    public static readonly DependencyProperty FullDescriptionProperty = Register<string?>();
    public static readonly DependencyProperty LandmarkTypeProperty = Register<AutomationLandmarkType?>();
    public static readonly DependencyProperty HierarchyLevelProperty = Register<int?>();
    public static readonly DependencyProperty LabeledByIdProperty = Register<string?>();
    public static readonly DependencyProperty DescribedByProperty = Register<IReadOnlyList<FrameworkElement>?>();
    public static readonly DependencyProperty FlowsToProperty = Register<IReadOnlyList<FrameworkElement>?>();
    public static readonly DependencyProperty FlowsFromProperty = Register<IReadOnlyList<FrameworkElement>?>();
    public static readonly DependencyProperty BackdropProperty = Register<BackdropChoice?>();
    public static readonly DependencyProperty SoundModeProperty = Register<ElementSoundMode?>();
    public static readonly DependencyProperty RequestedThemeProperty = Register<ElementTheme?>();
    public static readonly DependencyProperty IsDragRegionProperty = Register<bool?>();
    public static readonly DependencyProperty DragProperty = Register<bool>();
    public static readonly DependencyProperty BorderInlineStartProperty = Register<Thickness?>((d, _) => UpdateInsets(d));
    public static readonly DependencyProperty MarginInlineStartProperty = Register<double?>((d, _) => UpdateInsets(d));
    public static readonly DependencyProperty MarginInlineEndProperty = Register<double?>((d, _) => UpdateInsets(d));
    public static readonly DependencyProperty PaddingInlineStartProperty = Register<double?>((d, _) => UpdateInsets(d));
    public static readonly DependencyProperty PaddingInlineEndProperty = Register<double?>((d, _) => UpdateInsets(d));
    public static readonly DependencyProperty CanvasAnchorXProperty = Register<double?>();
    public static readonly DependencyProperty CanvasAnchorYProperty = Register<double?>();
    public static readonly DependencyProperty NineGridProperty = Register<Thickness?>();
    public static readonly DependencyProperty CharacterSpacingProperty = Register<int>((d, _) =>
    {
        if (d is UIElement element)
            element.InvalidateVisual();
    });
    public static readonly DependencyProperty MaxLinesProperty = Register<int>();
    public static readonly DependencyProperty IsTextSelectionEnabledProperty = Register<bool>();
    public static readonly DependencyProperty IsColorFontEnabledProperty = Register<bool>();
    public static readonly DependencyProperty IsTextScaleFactorEnabledProperty = Register<bool>();
    public static readonly DependencyProperty OpticalMarginAlignmentProperty = Register<OpticalMarginAlignment?>();
    public static readonly DependencyProperty TextLineBoundsProperty = Register<TextLineBounds?>();
    public static readonly DependencyProperty TextReadingOrderProperty = Register<TextReadingOrder?>();
    public static readonly DependencyProperty BackgroundTransitionDurationProperty = Register<TimeSpan?>();
    public static readonly DependencyProperty ContentTransitionsProperty = Register<TransitionCollection?>();
    public static readonly DependencyProperty ItemContainerTransitionsProperty = Register<TransitionCollection?>();
    public static readonly DependencyProperty OverlayInputPassThroughElementProperty = Register<FrameworkElement?>();
    public static readonly DependencyProperty NumberFormatterProperty = Register<INumberFormatter2?>();
    public static readonly DependencyProperty PasswordRevealModeProperty = Register<PasswordRevealMode>();
    public static readonly DependencyProperty InteractionStatesProperty = Register<InteractionStatesConfig?>();
    public static readonly DependencyProperty KeyframesProperty = Register<IReadOnlyList<KeyframeEntry>?>();
    public static readonly DependencyProperty StaggerProperty = Register<StaggerConfig?>();
    public static readonly DependencyProperty ConnectedAnimationProperty = Register<string?>();
    public static readonly DependencyProperty LayoutAnimationProperty = Register<LayoutAnimationConfig?>();
    public static readonly DependencyProperty ScrollAnimationProperty = Register<ScrollAnimationConfig?>();

    private static DependencyProperty Register<T>(PropertyChangedCallback? changed = null,
        [CallerMemberName] string name = "") =>
        DependencyProperty.RegisterAttached(name, typeof(T), typeof(WpfModifierProperties), new PropertyMetadata(default(T), changed));

    public static void SetAccessibilityView(DependencyObject d, AccessibilityView value) => d.SetValue(AccessibilityViewProperty, value);
    public static AccessibilityView GetAccessibilityView(DependencyObject d) => (AccessibilityView)d.GetValue(AccessibilityViewProperty);
    public static void SetFullDescription(DependencyObject d, string? value) => d.SetValue(FullDescriptionProperty, value);
    public static string? GetFullDescription(DependencyObject d) => (string?)d.GetValue(FullDescriptionProperty);
    public static void SetLandmarkType(DependencyObject d, AutomationLandmarkType? value) => d.SetValue(LandmarkTypeProperty, value);
    public static AutomationLandmarkType? GetLandmarkType(DependencyObject d) => (AutomationLandmarkType?)d.GetValue(LandmarkTypeProperty);
    public static void SetHierarchyLevel(DependencyObject d, int? value) => d.SetValue(HierarchyLevelProperty, value);
    public static int? GetHierarchyLevel(DependencyObject d) => (int?)d.GetValue(HierarchyLevelProperty);
    public static void SetLabeledById(DependencyObject d, string? value) => d.SetValue(LabeledByIdProperty, value);
    public static string? GetLabeledById(DependencyObject d) => (string?)d.GetValue(LabeledByIdProperty);

    private static void UpdateInsets(DependencyObject dependencyObject)
    {
        if (dependencyObject is not FrameworkElement element)
            return;
        var state = Insets.GetValue(element, static _ => new InsetState());
        if (!state.Captured)
        {
            state.Margin = element.Margin;
            state.Padding = element is Control initialControl ? initialControl.Padding : default;
            state.Border = element is Border initialBorder ? initialBorder.BorderThickness : default;
            state.Captured = true;
        }
        var margin = element.Margin;
        var start = (double?)element.GetValue(MarginInlineStartProperty);
        var end = (double?)element.GetValue(MarginInlineEndProperty);
        var rtl = element.FlowDirection == FlowDirection.RightToLeft;
        if (start.HasValue || end.HasValue)
        {
            var left = rtl ? end ?? margin.Left : start ?? margin.Left;
            var right = rtl ? start ?? margin.Right : end ?? margin.Right;
            element.Margin = new Thickness(left, margin.Top, right, margin.Bottom);
        }
        else if (state.Captured)
        {
            element.Margin = state.Margin;
        }

        if (element is Control control)
        {
            var padding = control.Padding;
            var pStart = (double?)element.GetValue(PaddingInlineStartProperty);
            var pEnd = (double?)element.GetValue(PaddingInlineEndProperty);
            if (pStart.HasValue || pEnd.HasValue)
            {
                var left = rtl ? pEnd ?? padding.Left : pStart ?? padding.Left;
                var right = rtl ? pStart ?? padding.Right : pEnd ?? padding.Right;
                control.Padding = new Thickness(left, padding.Top, right, padding.Bottom);
            }
            else if (state.Captured)
            {
                control.Padding = state.Padding;
            }
        }

        if (element is Border border && (Thickness?)element.GetValue(BorderInlineStartProperty) is { } inline)
        {
            var current = border.BorderThickness;
            border.BorderThickness = rtl
                ? new Thickness(current.Left, inline.Top, inline.Right, inline.Bottom)
                : new Thickness(inline.Left, inline.Top, current.Right, inline.Bottom);
        }
        else if (element is Border resetBorder && state.Captured)
        {
            resetBorder.BorderThickness = state.Border;
        }
    }
}

/// <summary>Runtime application for modifiers that are not ordinary dependency properties.</summary>
internal static class ModifierRuntime
{
    private sealed class InteractionState
    {
        public InteractionStatesConfig? Config;
        public bool Hover;
        public bool Pressed;
        public bool Focused;
        public Brush? Background;
        public Brush? Foreground;
        public Brush? BorderBrush;
        public double Opacity;
        public Transform? Transform;
        public readonly MouseEventHandler Enter;
        public readonly MouseEventHandler Leave;
        public readonly MouseButtonEventHandler Down;
        public readonly MouseButtonEventHandler Up;
        public readonly RoutedEventHandler GotFocus;
        public readonly RoutedEventHandler LostFocus;

        public InteractionState(FrameworkElement control)
        {
            if (control is Control c)
            {
                Background = c.Background;
                Foreground = c.Foreground;
                BorderBrush = c.BorderBrush;
            }
            Opacity = control.Opacity;
            Transform = control.RenderTransform;
            Enter = (_, _) => { Hover = true; Apply(control, this); };
            Leave = (_, _) => { Hover = false; Pressed = false; Apply(control, this); };
            Down = (_, _) => { Pressed = true; Apply(control, this); };
            Up = (_, _) => { Pressed = false; Apply(control, this); };
            GotFocus = (_, _) => { Focused = true; Apply(control, this); };
            LostFocus = (_, _) => { Focused = false; Apply(control, this); };
            control.MouseEnter += Enter;
            control.MouseLeave += Leave;
            control.MouseLeftButtonDown += Down;
            control.MouseLeftButtonUp += Up;
            control.GotFocus += GotFocus;
            control.LostFocus += LostFocus;
        }
    }

    private static readonly ConditionalWeakTable<FrameworkElement, InteractionState> InteractionStates = new();
    private static readonly ConditionalWeakTable<FrameworkElement, FlyoutState> Flyouts = new();
    private static readonly ConditionalWeakTable<FrameworkElement, CenterState> Centers = new();
    private static readonly ConditionalWeakTable<PasswordBox, PasswordRevealState> PasswordReveals = new();
    private static readonly object FlyoutClickKey = new();
    internal static readonly object CenterAtKey = new();

    private sealed class CenterState
    {
        public SizeChangedEventHandler? Handler;
        public RoutedEventHandler? Loaded;
    }

    private sealed class PasswordRevealState
    {
        public MouseButtonEventHandler? Pressed;
        public MouseButtonEventHandler? Released;
        public MouseEventHandler? Left;
    }

    private sealed class FlyoutState
    {
        public Element? Content;
        public ReactorHost? Host;
        public Popup? Popup;
        public RoutedEventHandler? Click;
        public MouseButtonEventHandler? Mouse;
    }

    internal static void BeforePatch(FrameworkElement control, Element element, Element? previous)
    {
        ApplyLayoutAnimation(control, element, previous);
        ApplyBackgroundTransition(control, element, previous);
        Apply(control, element);
    }

    private static void Apply(FrameworkElement control, Element element)
    {
        ApplyAccessibility(control, element.Accessibility);
        SetOrClear(control, WpfModifierProperties.BackdropProperty, element.Backdrop);
        SetOrClear(control, WpfModifierProperties.RequestedThemeProperty, element.RequestedTheme);
        SetOrClear(control, WpfModifierProperties.SoundModeProperty, element.ElementSoundMode);
        SetOrClear(control, WpfModifierProperties.InteractionStatesProperty, element.InteractionStates);
        SetOrClear(control, WpfModifierProperties.KeyframesProperty, element.KeyframeAnimations);
        SetOrClear(control, WpfModifierProperties.LayoutAnimationProperty, element.LayoutAnimation);
        SetOrClear(control, WpfModifierProperties.ScrollAnimationProperty, element.ScrollAnimation);
        SetOrClear(control, WpfModifierProperties.StaggerProperty, element.StaggerConfig);
        SetOrClear(control, WpfModifierProperties.ConnectedAnimationProperty, element.ConnectedAnimationKey);
        SetOrClear(control, WpfModifierProperties.ContentTransitionsProperty, element.ContentTransitions);

        if (element.InteractionStates is { } config)
        {
            var state = InteractionStates.GetValue(control, static c => new InteractionState(c));
            state.Config = config;
            Apply(control, state);
        }
        else if (InteractionStates.TryGetValue(control, out var existing))
        {
            existing.Config = null;
            Apply(control, existing);
        }

        ApplyFlyout(control, element.AttachedFlyout ?? element.ContextFlyout);
    }

    internal static void AfterLocalValues(FrameworkElement control, Element element)
    {
        if (control is PasswordBox passwordBox &&
            element.LocalValues.TryGetValue(WpfModifierProperties.PasswordRevealModeProperty, out var reveal) &&
            reveal is PasswordRevealMode mode)
        {
            ApplyPasswordReveal(passwordBox, mode);
        }
        else if (control is PasswordBox resetPassword)
        {
            ApplyPasswordReveal(resetPassword, PasswordRevealMode.Hidden);
        }

        if (control is TextBox textBox && element is NumberBoxElement number &&
            number.Value.HasValue &&
            element.LocalValues.TryGetValue(WpfModifierProperties.NumberFormatterProperty, out var formatter) &&
            formatter is INumberFormatter2 numberFormatter)
        {
            var formatted = numberFormatter.Format(number.Value.Value);
            if (!StringComparer.Ordinal.Equals(textBox.Text, formatted))
                textBox.Text = formatted;
        }

        if (control is TextBlock textBlock)
        {
            if (element.LocalValues.TryGetValue(WpfModifierProperties.CharacterSpacingProperty, out var spacingValue) &&
                spacingValue is int spacing && spacing != 0 &&
                element is TextBlockElement textElement)
            {
                // WPF has no CharacterSpacing dependency property. Preserve
                // the source text for automation while adding hair spaces to
                // the rendered string at the requested 1/1000-em interval.
                textBlock.Text = ExpandCharacterSpacing(textElement.Text, spacing);
                AutomationProperties.SetName(textBlock, textElement.Text);
            }
            else if (element is TextBlockElement plainTextElement)
            {
                textBlock.Text = plainTextElement.Text;
            }
            else if (element is RichTextBlockElement richTextElement && richTextElement.Paragraphs is null &&
                     element.LocalValues.TryGetValue(WpfModifierProperties.CharacterSpacingProperty, out var richSpacing) &&
                     richSpacing is int richSpacingValue && richSpacingValue != 0)
            {
                textBlock.Text = ExpandCharacterSpacing(richTextElement.Text, richSpacingValue);
            }
            if (element.LocalValues.TryGetValue(WpfModifierProperties.MaxLinesProperty, out var max) && max is int maxLines)
            {
                var lineHeight = textBlock.LineHeight;
                if (double.IsNaN(lineHeight) || lineHeight <= 0)
                    lineHeight = textBlock.FontSize * 1.2;
                textBlock.MaxHeight = maxLines > 0 ? lineHeight * maxLines : double.PositiveInfinity;
            }
            else
            {
                textBlock.MaxHeight = double.PositiveInfinity;
            }
        }

        if (InteractionStates.TryGetValue(control, out var state) &&
            !state.Hover && !state.Pressed && !state.Focused && control is Control current)
        {
            state.Background = current.Background;
            state.Foreground = current.Foreground;
            state.BorderBrush = current.BorderBrush;
            state.Opacity = control.Opacity;
            state.Transform = control.RenderTransform;
        }
    }

    private static string ExpandCharacterSpacing(string text, int spacing)
    {
        if (spacing <= 0 || text.Length < 2)
            return text;
        var count = Math.Max(1, (int)Math.Round(spacing / 1000d * 2d));
        var separator = new string('\u200A', count);
        return string.Join(separator, text.AsEnumerable());
    }

    private static void ApplyLayoutAnimation(FrameworkElement control, Element element, Element? previous)
    {
        if (element.LayoutAnimation is not { } config || previous is null ||
            !SystemParameters.ClientAreaAnimation)
            return;
        var oldWidth = previous.Modifiers.Width;
        var oldHeight = previous.Modifiers.Height;
        var newWidth = element.Modifiers.Width;
        var newHeight = element.Modifiers.Height;
        var duration = config.Duration <= TimeSpan.Zero ? TimeSpan.FromMilliseconds(300) : config.Duration;
        control.Dispatcher.BeginInvoke(() =>
        {
            if (config.AnimateSize && oldWidth is { } fromWidth && newWidth is { } toWidth && fromWidth != toWidth)
            {
                control.BeginAnimation(FrameworkElement.WidthProperty,
                    new DoubleAnimation(fromWidth, toWidth, duration) { FillBehavior = FillBehavior.Stop });
            }
            if (config.AnimateSize && oldHeight is { } fromHeight && newHeight is { } toHeight && fromHeight != toHeight)
            {
                control.BeginAnimation(FrameworkElement.HeightProperty,
                    new DoubleAnimation(fromHeight, toHeight, duration) { FillBehavior = FillBehavior.Stop });
            }
        });
    }

    private static void ApplyBackgroundTransition(FrameworkElement control, Element element, Element? previous)
    {
        if (!SystemParameters.ClientAreaAnimation || previous is null ||
            !element.LocalValues.TryGetValue(WpfModifierProperties.BackgroundTransitionDurationProperty, out var durationValue) ||
            durationValue is not TimeSpan duration || duration <= TimeSpan.Zero || control is not Control target)
            return;
        if (!previous.LocalValues.TryGetValue(Control.BackgroundProperty, out var oldValue) ||
            !element.LocalValues.TryGetValue(Control.BackgroundProperty, out var newValue) ||
            oldValue is not SolidColorBrush oldBrush || newValue is not SolidColorBrush newBrush ||
            oldBrush.Color == newBrush.Color)
            return;
        target.Background = new SolidColorBrush(oldBrush.Color);
        target.Background.BeginAnimation(SolidColorBrush.ColorProperty,
            new ColorAnimation(oldBrush.Color, newBrush.Color, duration) { FillBehavior = FillBehavior.Stop });
    }

    internal static void Clear(FrameworkElement control)
    {
        ClearCenterAt(control);
        if (control is PasswordBox passwordBox)
            ClearPasswordReveal(passwordBox);
        if (Flyouts.TryGetValue(control, out var flyout))
            ClearFlyout(control, flyout);
        if (InteractionStates.TryGetValue(control, out var interaction))
        {
            control.MouseEnter -= interaction.Enter;
            control.MouseLeave -= interaction.Leave;
            control.MouseLeftButtonDown -= interaction.Down;
            control.MouseLeftButtonUp -= interaction.Up;
            control.GotFocus -= interaction.GotFocus;
            control.LostFocus -= interaction.LostFocus;
            InteractionStates.Remove(control);
        }
    }

    private static void ApplyPasswordReveal(PasswordBox passwordBox, PasswordRevealMode mode)
    {
        passwordBox.PasswordChar = '\u25CF';
        if (mode != PasswordRevealMode.Peek)
        {
            ClearPasswordReveal(passwordBox);
            return;
        }

        var state = PasswordReveals.GetValue(passwordBox, static _ => new PasswordRevealState());
        if (state.Pressed is not null)
            return;
        state.Pressed = (_, _) => passwordBox.PasswordChar = '\0';
        state.Released = (_, _) => passwordBox.PasswordChar = '\u25CF';
        state.Left = (_, _) => passwordBox.PasswordChar = '\u25CF';
        passwordBox.PreviewMouseLeftButtonDown += state.Pressed;
        passwordBox.PreviewMouseLeftButtonUp += state.Released;
        passwordBox.MouseLeave += state.Left;
    }

    private static void ClearPasswordReveal(PasswordBox passwordBox)
    {
        if (!PasswordReveals.TryGetValue(passwordBox, out var state))
            return;
        if (state.Pressed is not null)
            passwordBox.PreviewMouseLeftButtonDown -= state.Pressed;
        if (state.Released is not null)
            passwordBox.PreviewMouseLeftButtonUp -= state.Released;
        if (state.Left is not null)
            passwordBox.MouseLeave -= state.Left;
        passwordBox.PasswordChar = '\u25CF';
        PasswordReveals.Remove(passwordBox);
    }

    internal static void CenterAt(FrameworkElement control, double x, double y)
    {
        var state = Centers.GetValue(control, static _ => new CenterState());
        if (state.Handler is null)
        {
            state.Handler = (_, _) =>
            {
                if (control.Parent is Canvas)
                {
                    Canvas.SetLeft(control, x - control.ActualWidth / 2d);
                    Canvas.SetTop(control, y - control.ActualHeight / 2d);
                }
            };
            state.Loaded = (_, _) =>
            {
                if (control.Parent is Canvas)
                {
                    Canvas.SetLeft(control, x - control.ActualWidth / 2d);
                    Canvas.SetTop(control, y - control.ActualHeight / 2d);
                }
            };
            control.SizeChanged += state.Handler;
            control.Loaded += state.Loaded;
        }
        if (control.Parent is Canvas)
        {
            Canvas.SetLeft(control, x - control.ActualWidth / 2d);
            Canvas.SetTop(control, y - control.ActualHeight / 2d);
        }
    }

    internal static void ClearCenterAt(FrameworkElement control)
    {
        if (!Centers.TryGetValue(control, out var state))
            return;
        if (state.Handler is not null)
        {
            control.SizeChanged -= state.Handler;
            if (state.Loaded is not null)
                control.Loaded -= state.Loaded;
        }
        Centers.Remove(control);
    }

    private static void ApplyAccessibility(FrameworkElement control, AccessibilityModifiers modifiers)
    {
        SetOrClear(control, WpfModifierProperties.AccessibilityViewProperty, modifiers.AccessibilityView);
        SetOrClear(control, WpfModifierProperties.FullDescriptionProperty, modifiers.FullDescription);
        SetOrClear(control, WpfModifierProperties.LandmarkTypeProperty, modifiers.LandmarkType);
        SetOrClear(control, WpfModifierProperties.HierarchyLevelProperty, modifiers.Level);
        SetOrClear(control, WpfModifierProperties.LabeledByIdProperty, modifiers.LabeledBy);
        if (modifiers.LabeledByRef?.Current is { } labeled)
            AutomationProperties.SetLabeledBy(control, labeled);
        else if (!string.IsNullOrWhiteSpace(modifiers.LabeledBy))
            AutomationProperties.SetName(control, modifiers.LabeledBy);
        SetReferenceList(control, WpfModifierProperties.DescribedByProperty, modifiers.DescribedByRefs);
        SetReferenceList(control, WpfModifierProperties.FlowsToProperty, modifiers.FlowsToRefs);
        SetReferenceList(control, WpfModifierProperties.FlowsFromProperty, modifiers.FlowsFromRefs);
    }

    private static void SetReferenceList(FrameworkElement control, DependencyProperty property, IReadOnlyList<ElementRef>? refs)
    {
        SetOrClear(control, property, refs?.Select(static reference => reference.Current).Where(static target => target is not null).Cast<FrameworkElement>().ToArray());
    }

    private static void SetOrClear(DependencyObject control, DependencyProperty property, object? value)
    {
        if (value is null)
            control.ClearValue(property);
        else
            control.SetValue(property, value);
    }

    private static void Apply(FrameworkElement control, InteractionState state)
    {
        var values = state.Pressed ? state.Config?.Pressed : state.Hover ? state.Config?.PointerOver : state.Focused ? state.Config?.Focused : null;
        if (values is null)
        {
            if (control is Control c)
            {
                c.Background = state.Background;
                c.Foreground = state.Foreground;
                c.BorderBrush = state.BorderBrush;
            }
            control.Opacity = state.Opacity;
            control.RenderTransform = state.Transform;
            return;
        }
        if (control is Control target)
        {
            if (values.Background is not null) target.Background = values.Background;
            if (values.Foreground is not null) target.Foreground = values.Foreground;
            if (values.BorderBrush is not null) target.BorderBrush = values.BorderBrush;
        }
        if (values.Opacity is { } opacity) control.Opacity = opacity;
        if (values.Scale is { } scale) control.RenderTransform = new ScaleTransform(scale, scale);
        else if (values.ScaleV is { } scaleV) control.RenderTransform = new ScaleTransform(scaleV.X, scaleV.Y);
        if (values.Translation is { } translation)
            control.RenderTransform = new TranslateTransform(translation.X, translation.Y);
    }

    private static void ApplyFlyout(FrameworkElement control, Element? content)
    {
        if (!Flyouts.TryGetValue(control, out var state))
            state = Flyouts.GetValue(control, static _ => new FlyoutState());
        if (ReferenceEquals(state.Content, content))
            return;
        ClearFlyout(control, state);
        if (content is null)
        {
            Flyouts.Remove(control);
            return;
        }

        state.Content = content;
        state.Host = new ReactorHost();
        state.Host.Mount(_ => content);
        state.Popup = new Popup
        {
            PlacementTarget = control,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            Child = state.Host,
        };
        state.Click = (_, _) => state.Popup.IsOpen = true;
        control.AddHandler(ButtonBase.ClickEvent, state.Click, true);
        state.Mouse = (_, _) => state.Popup.IsOpen = true;
        control.MouseRightButtonUp += state.Mouse;
    }

    private static void ClearFlyout(FrameworkElement control, FlyoutState state)
    {
        if (state.Click is not null)
            control.RemoveHandler(ButtonBase.ClickEvent, state.Click);
        if (state.Mouse is not null)
            control.MouseRightButtonUp -= state.Mouse;
        if (state.Popup is { } popup)
        {
            popup.SetCurrentValue(Popup.IsOpenProperty, false);
            popup.Child = null;
        }
        state.Host?.Dispose();
        state.Popup = null;
        state.Host = null;
        state.Content = null;
        state.Click = null;
        state.Mouse = null;
    }
}
