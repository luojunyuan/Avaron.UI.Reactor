using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Avaron.UI.Reactor.Hooks;

namespace Avaron.UI.Reactor;

public record GridAttached(int Row = 0, int Column = 0, int RowSpan = 1, int ColumnSpan = 1);

public record CanvasAttached(double Left = 0, double Top = 0)
{
    public double AnchorX { get; init; }
    public double AnchorY { get; init; }
}

public sealed record ScalarTransition
{
    public TimeSpan Duration { get; init; } = TimeSpan.FromMilliseconds(250);
}

public sealed record BrushTransition
{
    public TimeSpan Duration { get; init; } = TimeSpan.FromMilliseconds(300);
}

public record ImplicitTransitions
{
    public ScalarTransition? Opacity { get; init; }
    public ScalarTransition? Rotation { get; init; }
    public Vector3Transition? Scale { get; init; }
    public Vector3Transition? Translation { get; init; }
    public BrushTransition? Background { get; init; }
}

public record ThemeTransitions
{
    public Animation.Transition[]? Children { get; init; }
    public Animation.Transition[]? ItemContainer { get; init; }
}

public record ElementExtras
{
    public IReadOnlyDictionary<Type, object>? Attached { get; init; }
    public IReadOnlyDictionary<ContextBase, object?>? ContextValues { get; init; }
    public IReadOnlyDictionary<string, ThemeRef>? ThemeBindings { get; init; }
    public Elements.ResourceOverrides? ResourceOverrides { get; init; }
    public ImplicitTransitions? ImplicitTransitions { get; init; }
    public ThemeTransitions? ThemeTransitions { get; init; }
    public Animation.AnimationConfig? AnimationConfig { get; init; }
    public Animation.ElementTransition? ElementTransition { get; init; }
    public Animation.InteractionStatesConfig? InteractionStates { get; init; }
    public Animation.KeyframeEntry[]? KeyframeAnimations { get; init; }
    public LayoutAnimationConfig? LayoutAnimation { get; init; }
    public Animation.ScrollAnimationConfig? ScrollAnimation { get; init; }
    public string? ConnectedAnimationKey { get; init; }
    public Animation.StaggerConfig? StaggerConfig { get; init; }
    public Diagnostics.SourceLocation? CallSite { get; init; }
}

public abstract partial record Element
{
    public IReadOnlyDictionary<ContextBase, object?>? ContextValues
    {
        get => Extensions?.ContextValues;
        init => Extensions = (Extensions ?? new()) with { ContextValues = value };
    }
    public IReadOnlyDictionary<string, ThemeRef>? ThemeBindings
    {
        get => Extensions?.ThemeBindings;
        init => Extensions = (Extensions ?? new()) with { ThemeBindings = value };
    }
    public Elements.ResourceOverrides? ResourceOverrides
    {
        get => Extensions?.ResourceOverrides;
        init => Extensions = (Extensions ?? new()) with { ResourceOverrides = value };
    }
    public ImplicitTransitions? ImplicitTransitions
    {
        get => Extensions?.ImplicitTransitions;
        init => Extensions = (Extensions ?? new()) with { ImplicitTransitions = value };
    }
    public ThemeTransitions? ThemeTransitions
    {
        get => Extensions?.ThemeTransitions;
        init => Extensions = (Extensions ?? new()) with { ThemeTransitions = value };
    }
    public Animation.AnimationConfig? AnimationConfig
    {
        get => Extensions?.AnimationConfig;
        init => Extensions = (Extensions ?? new()) with { AnimationConfig = value };
    }
    public Animation.ElementTransition? ElementTransition
    {
        get => Extensions?.ElementTransition;
        init => Extensions = (Extensions ?? new()) with { ElementTransition = value };
    }
    public Animation.InteractionStatesConfig? InteractionStates
    {
        get => Extensions?.InteractionStates;
        init => Extensions = (Extensions ?? new()) with { InteractionStates = value };
    }
    public Animation.KeyframeEntry[]? KeyframeAnimations
    {
        get => Extensions?.KeyframeAnimations;
        init => Extensions = (Extensions ?? new()) with { KeyframeAnimations = value };
    }
    public LayoutAnimationConfig? LayoutAnimation
    {
        get => Extensions?.LayoutAnimation;
        init => Extensions = (Extensions ?? new()) with { LayoutAnimation = value };
    }
    public Animation.ScrollAnimationConfig? ScrollAnimation
    {
        get => Extensions?.ScrollAnimation;
        init => Extensions = (Extensions ?? new()) with { ScrollAnimation = value };
    }
    public string? ConnectedAnimationKey
    {
        get => Extensions?.ConnectedAnimationKey;
        init => Extensions = (Extensions ?? new()) with { ConnectedAnimationKey = value };
    }
    public Animation.StaggerConfig? StaggerConfig
    {
        get => Extensions?.StaggerConfig;
        init => Extensions = (Extensions ?? new()) with { StaggerConfig = value };
    }
}

public record LayoutModifiers
{
    public Thickness? Margin { get; init; }
    public Thickness? Padding { get; init; }
    public double? Width { get; init; }
    public double? Height { get; init; }
    public double? MinWidth { get; init; }
    public double? MinHeight { get; init; }
    public double? MaxWidth { get; init; }
    public double? MaxHeight { get; init; }
    public HorizontalAlignment? HorizontalAlignment { get; init; }
    public VerticalAlignment? VerticalAlignment { get; init; }
    public HorizontalAlignment? HorizontalContentAlignment { get; init; }
    public VerticalAlignment? VerticalContentAlignment { get; init; }
    public bool? IsVisible { get; init; }
    public double? MarginInlineStart { get; init; }
    public double? MarginInlineEnd { get; init; }
    public double? PaddingInlineStart { get; init; }
    public double? PaddingInlineEnd { get; init; }
    public Thickness? BorderInlineStart { get; init; }
    public ElementTheme? RequestedTheme { get; init; }

    public LayoutModifiers Merge(LayoutModifiers other) => this with
    {
        Margin = other.Margin ?? Margin,
        Padding = other.Padding ?? Padding,
        Width = other.Width ?? Width,
        Height = other.Height ?? Height,
        MinWidth = other.MinWidth ?? MinWidth,
        MinHeight = other.MinHeight ?? MinHeight,
        MaxWidth = other.MaxWidth ?? MaxWidth,
        MaxHeight = other.MaxHeight ?? MaxHeight,
        HorizontalAlignment = other.HorizontalAlignment ?? HorizontalAlignment,
        VerticalAlignment = other.VerticalAlignment ?? VerticalAlignment,
        HorizontalContentAlignment = other.HorizontalContentAlignment ?? HorizontalContentAlignment,
        VerticalContentAlignment = other.VerticalContentAlignment ?? VerticalContentAlignment,
        IsVisible = other.IsVisible ?? IsVisible,
        MarginInlineStart = other.MarginInlineStart ?? MarginInlineStart,
        MarginInlineEnd = other.MarginInlineEnd ?? MarginInlineEnd,
        PaddingInlineStart = other.PaddingInlineStart ?? PaddingInlineStart,
        PaddingInlineEnd = other.PaddingInlineEnd ?? PaddingInlineEnd,
        BorderInlineStart = other.BorderInlineStart ?? BorderInlineStart,
        RequestedTheme = other.RequestedTheme ?? RequestedTheme,
    };
}

public record VisualModifiers
{
    public Brush? Background { get; init; }
    public Brush? Foreground { get; init; }
    public Brush? BorderBrush { get; init; }
    public Thickness? BorderThickness { get; init; }
    public CornerRadius? CornerRadius { get; init; }
    public double? Opacity { get; init; }
    public Vector3? Scale { get; init; }
    public float? Rotation { get; init; }
    public Vector3? Translation { get; init; }
    public Vector3? CenterPoint { get; init; }
    public Vector2? TransformOrigin { get; init; }

    public VisualModifiers Merge(VisualModifiers other) => this with
    {
        Background = other.Background ?? Background,
        Foreground = other.Foreground ?? Foreground,
        BorderBrush = other.BorderBrush ?? BorderBrush,
        BorderThickness = other.BorderThickness ?? BorderThickness,
        CornerRadius = other.CornerRadius ?? CornerRadius,
        Opacity = other.Opacity ?? Opacity,
        Scale = other.Scale ?? Scale,
        Rotation = other.Rotation ?? Rotation,
        Translation = other.Translation ?? Translation,
        CenterPoint = other.CenterPoint ?? CenterPoint,
        TransformOrigin = other.TransformOrigin ?? TransformOrigin,
    };
}

/// <summary>Copy-on-write modifier groups with right-hand precedence for specified values.</summary>
public sealed partial record ElementModifiers
{
    public LayoutModifiers? Layout { get; init; }
    public VisualModifiers? Visual { get; init; }

    public Thickness? Margin
    {
        get => Layout?.Margin;
        init => Layout = (Layout ?? new()) with { Margin = value };
    }
    public Thickness? Padding
    {
        get => Layout?.Padding;
        init => Layout = (Layout ?? new()) with { Padding = value };
    }
    public double? Width
    {
        get => Layout?.Width;
        init => Layout = (Layout ?? new()) with { Width = value };
    }
    public double? Height
    {
        get => Layout?.Height;
        init => Layout = (Layout ?? new()) with { Height = value };
    }
    public double? MinWidth
    {
        get => Layout?.MinWidth;
        init => Layout = (Layout ?? new()) with { MinWidth = value };
    }
    public double? MinHeight
    {
        get => Layout?.MinHeight;
        init => Layout = (Layout ?? new()) with { MinHeight = value };
    }
    public double? MaxWidth
    {
        get => Layout?.MaxWidth;
        init => Layout = (Layout ?? new()) with { MaxWidth = value };
    }
    public double? MaxHeight
    {
        get => Layout?.MaxHeight;
        init => Layout = (Layout ?? new()) with { MaxHeight = value };
    }
    public HorizontalAlignment? HorizontalAlignment
    {
        get => Layout?.HorizontalAlignment;
        init => Layout = (Layout ?? new()) with { HorizontalAlignment = value };
    }
    public VerticalAlignment? VerticalAlignment
    {
        get => Layout?.VerticalAlignment;
        init => Layout = (Layout ?? new()) with { VerticalAlignment = value };
    }
    public HorizontalAlignment? HorizontalContentAlignment
    {
        get => Layout?.HorizontalContentAlignment;
        init => Layout = (Layout ?? new()) with { HorizontalContentAlignment = value };
    }
    public VerticalAlignment? VerticalContentAlignment
    {
        get => Layout?.VerticalContentAlignment;
        init => Layout = (Layout ?? new()) with { VerticalContentAlignment = value };
    }
    public bool? IsVisible
    {
        get => Layout?.IsVisible;
        init => Layout = (Layout ?? new()) with { IsVisible = value };
    }
    public double? MarginInlineStart
    {
        get => Layout?.MarginInlineStart;
        init => Layout = (Layout ?? new()) with { MarginInlineStart = value };
    }
    public double? MarginInlineEnd
    {
        get => Layout?.MarginInlineEnd;
        init => Layout = (Layout ?? new()) with { MarginInlineEnd = value };
    }
    public double? PaddingInlineStart
    {
        get => Layout?.PaddingInlineStart;
        init => Layout = (Layout ?? new()) with { PaddingInlineStart = value };
    }
    public double? PaddingInlineEnd
    {
        get => Layout?.PaddingInlineEnd;
        init => Layout = (Layout ?? new()) with { PaddingInlineEnd = value };
    }
    public Thickness? BorderInlineStart
    {
        get => Layout?.BorderInlineStart;
        init => Layout = (Layout ?? new()) with { BorderInlineStart = value };
    }
    public ElementTheme? RequestedTheme
    {
        get => Layout?.RequestedTheme;
        init => Layout = (Layout ?? new()) with { RequestedTheme = value };
    }
    public Brush? Background
    {
        get => Visual?.Background;
        init => Visual = (Visual ?? new()) with { Background = value };
    }
    public Brush? Foreground
    {
        get => Visual?.Foreground;
        init => Visual = (Visual ?? new()) with { Foreground = value };
    }
    public Brush? BorderBrush
    {
        get => Visual?.BorderBrush;
        init => Visual = (Visual ?? new()) with { BorderBrush = value };
    }
    public Thickness? BorderThickness
    {
        get => Visual?.BorderThickness;
        init => Visual = (Visual ?? new()) with { BorderThickness = value };
    }
    public CornerRadius? CornerRadius
    {
        get => Visual?.CornerRadius;
        init => Visual = (Visual ?? new()) with { CornerRadius = value };
    }
    public double? Opacity
    {
        get => Visual?.Opacity;
        init => Visual = (Visual ?? new()) with { Opacity = value };
    }
    public Vector3? Scale
    {
        get => Visual?.Scale;
        init => Visual = (Visual ?? new()) with { Scale = value };
    }
    public float? Rotation
    {
        get => Visual?.Rotation;
        init => Visual = (Visual ?? new()) with { Rotation = value };
    }
    public Vector3? Translation
    {
        get => Visual?.Translation;
        init => Visual = (Visual ?? new()) with { Translation = value };
    }
    public Vector3? CenterPoint
    {
        get => Visual?.CenterPoint;
        init => Visual = (Visual ?? new()) with { CenterPoint = value };
    }
    public Vector2? TransformOrigin
    {
        get => Visual?.TransformOrigin;
        init => Visual = (Visual ?? new()) with { TransformOrigin = value };
    }

    // WPF also distinguishes Hidden (reserves layout space) from Collapsed.
    private readonly bool _hidden;
    public Visibility? Visibility
    {
        get => IsVisible switch
        {
            true => System.Windows.Visibility.Visible,
            false => _hidden ? System.Windows.Visibility.Hidden : System.Windows.Visibility.Collapsed,
            _ => null
        };
        init
        {
            _hidden = value == System.Windows.Visibility.Hidden;
            IsVisible = value is null ? null : value == System.Windows.Visibility.Visible;
        }
    }

    public string? ToolTip { get; init; }
    public Element? RichToolTip { get; init; }
    public PlacementMode? ToolTipPlacement { get; init; }
    public ElementRef? ToolTipPlacementTargetRef { get; init; }
    public Element? AttachedFlyout { get; init; }
    public Element? ContextFlyout { get; init; }
    public bool? IsEnabled { get; init; }
    public string? AutomationName { get; init; }
    public string? AutomationId { get; init; }
    public ElementSoundMode? ElementSoundMode { get; init; }
    public Action<FrameworkElement>? OnMountAction { get; init; }
    public Action<FrameworkElement>? OnUnmountAction { get; init; }
    public FontFamily? FontFamily { get; init; }
    public double? FontSize { get; init; }
    public FontWeight? FontWeight { get; init; }
    public bool? IsDragRegion { get; init; }
    public AutomationHeadingLevel? HeadingLevel { get; init; }
    public bool? IsTabStop { get; init; }
    public bool? IsHitTestVisible { get; init; }
    public int? TabIndex { get; init; }
    public string? AccessKey { get; init; }
    public Input.XYFocusKeyboardNavigationMode? XYFocusKeyboardNavigation { get; init; }
    public ElementRef? XYFocusUpRef { get; init; }
    public ElementRef? XYFocusDownRef { get; init; }
    public ElementRef? XYFocusLeftRef { get; init; }
    public ElementRef? XYFocusRightRef { get; init; }
    public ElementRef? Ref { get; init; }
    public BackdropChoice? Backdrop { get; init; }
    public AccessibilityModifiers? Accessibility { get; init; }
    public FocusTrapHandle? FocusTrap { get; init; }
    public Action<object, SizeChangedEventArgs>? OnSizeChanged { get; init; }
    public Action<object, RoutedEventArgs>? OnGotFocus { get; init; }
    public Action<object, RoutedEventArgs>? OnLostFocus { get; init; }
    public Action<object, KeyRoutedEventArgs>? OnKeyDown { get; init; }
    public Action<object, KeyRoutedEventArgs>? OnKeyUp { get; init; }
    public Action<object, KeyRoutedEventArgs>? OnPreviewKeyDown { get; init; }
    public Action<object, KeyRoutedEventArgs>? OnPreviewKeyUp { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerPressed { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerReleased { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerEntered { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerExited { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerMoved { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerWheelChanged { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerCaptureLost { get; init; }
    public Action<object, TappedRoutedEventArgs>? OnTapped { get; init; }
    public Action<object, RightTappedRoutedEventArgs>? OnRightTapped { get; init; }
    public Action<object, DoubleTappedRoutedEventArgs>? OnDoubleTapped { get; init; }
    public Action<UIElement, CharacterReceivedRoutedEventArgs>? OnCharacterReceived { get; init; }
    public Action<UIElement, AccessKeyDisplayRequestedEventArgs>? OnAccessKeyDisplayRequested { get; init; }
    public Action<object, PointerRoutedEventArgs>? OnPointerCanceled { get; init; }
    public Action<object, HoldingRoutedEventArgs>? OnHolding { get; init; }

    public ElementModifiers Merge(ElementModifiers other) => this with
    {
        Layout = other.Layout is null ? Layout : Layout?.Merge(other.Layout) ?? other.Layout,
        Visual = other.Visual is null ? Visual : Visual?.Merge(other.Visual) ?? other.Visual,
        Visibility = other.Visibility ?? Visibility,
        ToolTip = other.ToolTip ?? ToolTip,
        RichToolTip = other.RichToolTip ?? RichToolTip,
        ToolTipPlacement = other.ToolTipPlacement ?? ToolTipPlacement,
        ToolTipPlacementTargetRef = other.ToolTipPlacementTargetRef ?? ToolTipPlacementTargetRef,
        AttachedFlyout = other.AttachedFlyout ?? AttachedFlyout,
        ContextFlyout = other.ContextFlyout ?? ContextFlyout,
        IsEnabled = other.IsEnabled ?? IsEnabled,
        AutomationName = other.AutomationName ?? AutomationName,
        AutomationId = other.AutomationId ?? AutomationId,
        ElementSoundMode = other.ElementSoundMode ?? ElementSoundMode,
        OnMountAction = other.OnMountAction ?? OnMountAction,
        OnUnmountAction = other.OnUnmountAction ?? OnUnmountAction,
        FontFamily = other.FontFamily ?? FontFamily,
        FontSize = other.FontSize ?? FontSize,
        FontWeight = other.FontWeight ?? FontWeight,
        IsDragRegion = other.IsDragRegion ?? IsDragRegion,
        HeadingLevel = other.HeadingLevel ?? HeadingLevel,
        IsTabStop = other.IsTabStop ?? IsTabStop,
        IsHitTestVisible = other.IsHitTestVisible ?? IsHitTestVisible,
        TabIndex = other.TabIndex ?? TabIndex,
        AccessKey = other.AccessKey ?? AccessKey,
        XYFocusKeyboardNavigation = other.XYFocusKeyboardNavigation ?? XYFocusKeyboardNavigation,
        XYFocusUpRef = other.XYFocusUpRef ?? XYFocusUpRef,
        XYFocusDownRef = other.XYFocusDownRef ?? XYFocusDownRef,
        XYFocusLeftRef = other.XYFocusLeftRef ?? XYFocusLeftRef,
        XYFocusRightRef = other.XYFocusRightRef ?? XYFocusRightRef,
        Ref = other.Ref ?? Ref,
        Backdrop = other.Backdrop ?? Backdrop,
        Accessibility = other.Accessibility is null ? Accessibility : Accessibility?.Merge(other.Accessibility) ?? other.Accessibility,
        FocusTrap = other.FocusTrap ?? FocusTrap,
        OnSizeChanged = other.OnSizeChanged ?? OnSizeChanged,
        OnGotFocus = other.OnGotFocus ?? OnGotFocus,
        OnLostFocus = other.OnLostFocus ?? OnLostFocus,
        OnKeyDown = other.OnKeyDown ?? OnKeyDown,
        OnKeyUp = other.OnKeyUp ?? OnKeyUp,
        OnPreviewKeyDown = other.OnPreviewKeyDown ?? OnPreviewKeyDown,
        OnPreviewKeyUp = other.OnPreviewKeyUp ?? OnPreviewKeyUp,
        OnPointerPressed = other.OnPointerPressed ?? OnPointerPressed,
        OnPointerReleased = other.OnPointerReleased ?? OnPointerReleased,
        OnPointerEntered = other.OnPointerEntered ?? OnPointerEntered,
        OnPointerExited = other.OnPointerExited ?? OnPointerExited,
        OnPointerMoved = other.OnPointerMoved ?? OnPointerMoved,
        OnPointerWheelChanged = other.OnPointerWheelChanged ?? OnPointerWheelChanged,
        OnPointerCaptureLost = other.OnPointerCaptureLost ?? OnPointerCaptureLost,
        OnTapped = other.OnTapped ?? OnTapped,
        OnRightTapped = other.OnRightTapped ?? OnRightTapped,
        OnDoubleTapped = other.OnDoubleTapped ?? OnDoubleTapped,
        OnCharacterReceived = other.OnCharacterReceived ?? OnCharacterReceived,
        OnAccessKeyDisplayRequested = other.OnAccessKeyDisplayRequested ?? OnAccessKeyDisplayRequested,
        OnPointerCanceled = other.OnPointerCanceled ?? OnPointerCanceled,
        OnHolding = other.OnHolding ?? OnHolding,
        Pan = other.Pan ?? Pan,
        Pinch = other.Pinch ?? Pinch,
        Rotate = other.Rotate ?? Rotate,
        LongPress = other.LongPress ?? LongPress,
        DragSource = other.DragSource ?? DragSource,
        DropTarget = other.DropTarget ?? DropTarget,
    };
}
