using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Avaron.UI.Reactor.Animation;
using Avaron.UI.Reactor.Core.V1Protocol;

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
    /// <summary>WPF metadata for the WinUI RichTextBlock selection brush.</summary>
    public static readonly DependencyProperty SelectionHighlightColorProperty = Register<Brush?>();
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
    public static readonly DependencyProperty ScrollAnimationProperty = Register<ScrollAnimationConfig?>(static (d, args) =>
    {
        if (d is FrameworkElement target)
            ScrollAnimationRuntime.Apply(target, args.OldValue as ScrollAnimationConfig, args.NewValue as ScrollAnimationConfig);
    });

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
    private sealed class CenterState
    {
        public required CanvasAttached Placement;
    }

    private sealed class PasswordRevealState
    {
        public RoutedEventHandler? Loaded;
        public RoutedEventHandler? Unloaded;
        public RoutedEventHandler? LostFocus;
        public RoutedEventHandler? PasswordChanged;
        public PasswordRevealAdorner? Adorner;
        public AdornerLayer? Layer;
        public bool Active;
    }

    private sealed class CharacterSpacingState
    {
        public double OriginalMinWidth;
        public double AppliedMinWidth;
        public TextEffect[] Effects = [];
        public bool Captured;
    }

    private static readonly ConditionalWeakTable<TextBlock, CharacterSpacingState> CharacterSpacings = new();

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
        if (control is PasswordBox passwordBox)
        {
            var mode = element is PasswordBoxElement passwordElement
                ? passwordElement.PasswordRevealMode
                : element.LocalValues.TryGetValue(WpfModifierProperties.PasswordRevealModeProperty, out var reveal) &&
                  reveal is PasswordRevealMode localMode
                    ? localMode
                    : PasswordRevealMode.Hidden;
            var mask = element is PasswordBoxElement { PasswordChar: { Length: 1 } passwordChar }
                ? passwordChar[0]
                : '\u25CF';
            ApplyPasswordReveal(passwordBox, mode, mask);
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
            if (element is TextBlockElement textElement &&
                (element.LocalValues.TryGetValue(WpfModifierProperties.CharacterSpacingProperty, out var spacingValue) &&
                 spacingValue is int spacing && spacing != 0 ||
                 textElement.CharacterSpacing != 0))
            {
                var effectiveSpacing = spacingValue as int? ?? textElement.CharacterSpacing;
                ApplyCharacterSpacing(textBlock, textElement.Text, effectiveSpacing);
                AutomationProperties.SetName(textBlock, textElement.Text);
            }
            else if (element is TextBlockElement plainTextElement)
            {
                ClearCharacterSpacing(textBlock);
                textBlock.Text = plainTextElement.Text;
            }
            else if (element is RichTextBlockElement richTextElement && richTextElement.Paragraphs is null &&
                     ((element.LocalValues.TryGetValue(WpfModifierProperties.CharacterSpacingProperty, out var richSpacing) &&
                       richSpacing is int richSpacingValue && richSpacingValue != 0) ||
                      richTextElement.CharacterSpacing != 0))
            {
                var effectiveSpacing = richSpacing as int? ?? richTextElement.CharacterSpacing;
                ApplyCharacterSpacing(textBlock, richTextElement.Text, effectiveSpacing);
            }
            else
            {
                // Paragraphs and inline UI retain their native WPF structure;
                // spacing is intentionally not emulated by rewriting Text.
                ClearCharacterSpacing(textBlock);
            }
            var maxLines = element.LocalValues.TryGetValue(WpfModifierProperties.MaxLinesProperty, out var max) && max is int localMax
                ? localMax
                : element switch
                {
                    TextBlockElement textElementValue => textElementValue.MaxLines,
                    RichTextBlockElement richTextElement => richTextElement.MaxLines,
                    _ => 0,
                };
            if (maxLines > 0)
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

        ScrollAnimationRuntime.Refresh(control, element);
    }

    private static void ApplyCharacterSpacing(TextBlock textBlock, string text, int spacing)
    {
        if (spacing <= 0 || text.Length < 2)
        {
            ClearCharacterSpacing(textBlock);
            return;
        }

        var state = CharacterSpacings.GetValue(textBlock, static _ => new CharacterSpacingState());
        if (!state.Captured)
        {
            state.OriginalMinWidth = textBlock.MinWidth;
            state.Effects = textBlock.TextEffects.Cast<TextEffect>().ToArray();
            state.Captured = true;
        }

        var boundaries = StringInfo.ParseCombiningCharacters(text);
        var extra = Math.Max(0d, spacing / 1000d * textBlock.FontSize);
        textBlock.TextEffects.Clear();
        for (var i = 0; i < boundaries.Length; i++)
        {
            var start = boundaries[i];
            var count = (i + 1 < boundaries.Length ? boundaries[i + 1] : text.Length) - start;
            textBlock.TextEffects.Add(new TextEffect
            {
                PositionStart = start,
                PositionCount = count,
                Transform = new TranslateTransform(i * extra, 0),
            });
        }

        // TextEffects preserve Text and its inline structure. Increase the
        // measured width so the translated glyphs are not clipped by layout.
        var typeface = new Typeface(textBlock.FontFamily, textBlock.FontStyle,
            textBlock.FontWeight, textBlock.FontStretch);
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture,
            textBlock.FlowDirection, typeface, textBlock.FontSize,
            textBlock.Foreground ?? Brushes.Black, 1d);
        state.AppliedMinWidth = Math.Max(state.OriginalMinWidth,
            formatted.Width + extra * Math.Max(0, boundaries.Length - 1));
        textBlock.MinWidth = state.AppliedMinWidth;
    }

    private static void ClearCharacterSpacing(TextBlock textBlock)
    {
        if (!CharacterSpacings.TryGetValue(textBlock, out var state))
            return;
        textBlock.TextEffects.Clear();
        foreach (var effect in state.Effects)
            textBlock.TextEffects.Add(effect);
        textBlock.MinWidth = state.OriginalMinWidth;
        CharacterSpacings.Remove(textBlock);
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
        ScrollAnimationRuntime.Clear(control);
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

    private static void ApplyPasswordReveal(PasswordBox passwordBox, PasswordRevealMode mode, char mask)
    {
        passwordBox.PasswordChar = mask;
        if (mode != PasswordRevealMode.Peek)
        {
            ClearPasswordReveal(passwordBox);
            return;
        }

        var state = PasswordReveals.GetValue(passwordBox, static _ => new PasswordRevealState());
        if (state.Loaded is not null)
        {
            EnsurePasswordRevealAdorner(passwordBox, state);
            return;
        }

        state.Loaded = (_, _) => EnsurePasswordRevealAdorner(passwordBox, state);
        state.Unloaded = (_, _) => RemovePasswordRevealAdorner(passwordBox, state);
        state.LostFocus = (_, _) => HidePasswordReveal(state);
        state.PasswordChanged = (_, _) =>
        {
            if (state.Active)
                state.Adorner?.ShowPassword(passwordBox.Password);
        };
        passwordBox.Loaded += state.Loaded;
        passwordBox.Unloaded += state.Unloaded;
        passwordBox.LostFocus += state.LostFocus;
        passwordBox.PasswordChanged += state.PasswordChanged;
        EnsurePasswordRevealAdorner(passwordBox, state);
    }

    private static void ClearPasswordReveal(PasswordBox passwordBox)
    {
        if (!PasswordReveals.TryGetValue(passwordBox, out var state))
            return;
        if (state.Loaded is not null)
            passwordBox.Loaded -= state.Loaded;
        if (state.Unloaded is not null)
            passwordBox.Unloaded -= state.Unloaded;
        if (state.LostFocus is not null)
            passwordBox.LostFocus -= state.LostFocus;
        if (state.PasswordChanged is not null)
            passwordBox.PasswordChanged -= state.PasswordChanged;
        RemovePasswordRevealAdorner(passwordBox, state);
        PasswordReveals.Remove(passwordBox);
    }

    private static void EnsurePasswordRevealAdorner(PasswordBox passwordBox, PasswordRevealState state)
    {
        var layer = AdornerLayer.GetAdornerLayer(passwordBox);
        if (layer is null)
            return;
        if (state.Adorner is not null && ReferenceEquals(state.Layer, layer))
            return;
        RemovePasswordRevealAdorner(passwordBox, state);
        PasswordRevealAdorner? adorner = null;
        adorner = new PasswordRevealAdorner(
            passwordBox,
            () =>
            {
                state.Active = true;
                adorner?.ShowPassword(passwordBox.Password);
            },
            () => HidePasswordReveal(state));
        state.Layer = layer;
        state.Adorner = adorner;
        layer.Add(adorner);
    }

    private static void HidePasswordReveal(PasswordRevealState state)
    {
        state.Active = false;
        state.Adorner?.HidePassword();
    }

    private static void RemovePasswordRevealAdorner(PasswordBox passwordBox, PasswordRevealState state)
    {
        HidePasswordReveal(state);
        if (state.Adorner is { } adorner && state.Layer is { } layer)
            layer.Remove(adorner);
        state.Adorner?.Dispose();
        state.Adorner = null;
        state.Layer = null;
    }

    private sealed class PasswordPreviewText : TextBlock
    {
        // Keep transient plaintext out of the UI Automation tree.
        protected override System.Windows.Automation.Peers.AutomationPeer? OnCreateAutomationPeer() => null;
    }

    private sealed class PasswordRevealAdorner : Adorner
    {
        private readonly Grid _root;
        private readonly TextBlock _text;
        private readonly Button _button;
        private readonly MouseButtonEventHandler _pressed;
        private readonly MouseButtonEventHandler _released;
        private readonly MouseEventHandler _left;
        private readonly Action _begin;
        private readonly Action _end;

        internal PasswordRevealAdorner(PasswordBox passwordBox, Action begin, Action end)
            : base(passwordBox)
        {
            _begin = begin;
            _end = end;
            IsHitTestVisible = true;
            // The input area must still receive clicks and text-selection gestures.
            _root = new Grid();
            _root.ColumnDefinitions.Add(new ColumnDefinition());
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _text = new PasswordPreviewText
            {
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = passwordBox.Padding,
                Foreground = passwordBox.Foreground,
                Background = passwordBox.Background,
            };
            _button = new Button
            {
                Content = "◉",
                Width = 28,
                Padding = new Thickness(0),
                Focusable = false,
                ToolTip = "Show password while pressed",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
            };
            Grid.SetColumn(_button, 1);
            _root.Children.Add(_text);
            _root.Children.Add(_button);
            AddVisualChild(_root);
            AddLogicalChild(_root);

            _pressed = (_, args) =>
            {
                if (!passwordBox.IsEnabled || !passwordBox.IsVisible) return;
                _begin();
                _button.CaptureMouse();
                args.Handled = true;
            };
            _released = (_, args) =>
            {
                _end();
                if (_button.IsMouseCaptured)
                    _button.ReleaseMouseCapture();
                args.Handled = true;
            };
            _left = (_, _) => _end();
            _button.PreviewMouseLeftButtonDown += _pressed;
            _button.PreviewMouseLeftButtonUp += _released;
            _button.MouseLeave += _left;
            _button.LostMouseCapture += _left;
        }

        internal void ShowPassword(string password)
        {
            _text.Text = password;
            _text.Visibility = Visibility.Visible;
        }

        internal void HidePassword()
        {
            _text.Visibility = Visibility.Collapsed;
            _text.Text = string.Empty;
        }

        internal void Dispose()
        {
            _button.PreviewMouseLeftButtonDown -= _pressed;
            _button.PreviewMouseLeftButtonUp -= _released;
            _button.MouseLeave -= _left;
            _button.LostMouseCapture -= _left;
            if (_button.IsMouseCaptured) _button.ReleaseMouseCapture();
            HidePassword();
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => index == 0 ? _root : throw new ArgumentOutOfRangeException(nameof(index));
        protected override Size MeasureOverride(Size constraint)
        {
            var bounds = AdornedElement.RenderSize;
            _root.Measure(bounds);
            return bounds;
        }
        protected override Size ArrangeOverride(Size finalSize)
        {
            _root.Arrange(new Rect(finalSize));
            return finalSize;
        }
    }

    internal static void PlaceOnCanvas(FrameworkElement control, Element element)
    {
        var placement = element.GetAttached<CanvasAttached>();
        if (placement is null || (placement.AnchorX == 0 && placement.AnchorY == 0))
        {
            ClearCenterAt(control);
            Canvas.SetLeft(control, element.CanvasLeft ?? double.NaN);
            Canvas.SetTop(control, element.CanvasTop ?? double.NaN);
            return;
        }

        if (Centers.TryGetValue(control, out var entry))
            entry.Placement = placement;
        else
        {
            Centers.Add(control, new CenterState { Placement = placement });
            control.SizeChanged += AnchorSizeChanged;
        }
        Position(control, placement);
    }

    private static void AnchorSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (sender is FrameworkElement control && Centers.TryGetValue(control, out var entry))
            Position(control, entry.Placement);
    }

    private static void Position(FrameworkElement control, CanvasAttached placement)
    {
        Canvas.SetLeft(control, placement.Left - control.ActualWidth * placement.AnchorX);
        Canvas.SetTop(control, placement.Top - control.ActualHeight * placement.AnchorY);
    }

    private static void ClearCenterAt(FrameworkElement control)
    {
        if (Centers.Remove(control))
            control.SizeChanged -= AnchorSizeChanged;
    }

    private static void ApplyAccessibility(FrameworkElement control, AccessibilityModifiers modifiers)
    {
        SetOrClear(control, WpfModifierProperties.AccessibilityViewProperty, modifiers.AccessibilityView);
        SetOrClear(control, WpfModifierProperties.FullDescriptionProperty, modifiers.FullDescription);
        SetOrClear(control, WpfModifierProperties.LandmarkTypeProperty, modifiers.LandmarkType);
        SetOrClear(control, WpfModifierProperties.HierarchyLevelProperty, modifiers.Level);
        SetOrClear(control, WpfModifierProperties.LabeledByIdProperty, modifiers.LabeledBy);
        const int labelSlot = 200_030;
        if (modifiers.LabeledByRef is { } label)
            ReferenceEdgeWiring.WireReferenceEdge(control, labelSlot, label, static (owner, target) =>
                SetOrClear(owner, AutomationProperties.LabeledByProperty, target));
        else
            ReferenceEdgeWiring.ClearReferenceEdge(control, labelSlot);
        SetReferenceList(control, 200_031, WpfModifierProperties.DescribedByProperty, modifiers.DescribedByRefs);
        SetReferenceList(control, 200_032, WpfModifierProperties.FlowsToProperty, modifiers.FlowsToRefs);
        SetReferenceList(control, 200_033, WpfModifierProperties.FlowsFromProperty, modifiers.FlowsFromRefs);
    }

    private static void SetReferenceList(FrameworkElement control, int slot, DependencyProperty property, IReadOnlyList<ElementRef>? refs)
    {
        if (refs is null)
        {
            ReferenceEdgeWiring.ClearReferenceEdge(control, slot);
            return;
        }
        ReferenceEdgeWiring.WireReferenceListEdge(control, slot, refs,
            owner => owner.SetValue(property, refs.Select(r => r.Current).OfType<FrameworkElement>().ToArray()),
            owner => owner.ClearValue(property));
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
