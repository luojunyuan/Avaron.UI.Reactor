using System.Windows;
using System.Runtime.CompilerServices;
using Avaron.UI.Reactor.Hooks;

namespace Avaron.UI.Reactor;

/// <summary>Fluent modifiers for immutable WPF element records.</summary>
public static partial class ElementExtensions
{
    /// <summary>Attaches the calling C# source location to an element for diagnostics and tooling.</summary>
    public static Element AtSource(
        this Element element,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int line = 0) =>
        element with { Source = new Diagnostics.SourceLocation(filePath, line, 0) };

    /// <summary>Assigns a stable ref to the native control created for this element.</summary>
    public static Element WithElementRef(this Element element, Ref<System.Windows.FrameworkElement?> elementRef) =>
        element with { FrameworkElementRef = elementRef };

    /// <summary>Traps Tab and Shift+Tab focus within this element while the handle is active.</summary>
    public static T FocusTrap<T>(this T element, FocusTrapHandle handle) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(handle);
        return (T)(element with { Modifiers = element.Modifiers with { FocusTrap = handle } });
    }

    public static T WithKey<T>(this T el, string key) where T : Element =>
        ReferenceEquals(el.Key, key) ? el : el with { Key = key };


    public static T WithKey<T, TKey>(this T el, TKey item) where T : Element where TKey : IReactorKeyed
    {
        ArgumentNullException.ThrowIfNull(item);
        return el.WithKey(item.Key);
    }

    public static T Size<T>(this T el, double width, double height) where T : Element => el.Width(width).Height(height);
    public static T HAlign<T>(this T el, HorizontalAlignment alignment) where T : Element => el.HorizontalAlignment(alignment);
    public static T VAlign<T>(this T el, VerticalAlignment alignment) where T : Element => el.VerticalAlignment(alignment);
    public static T Center<T>(this T el) where T : Element =>
        el.HAlign(System.Windows.HorizontalAlignment.Center).VAlign(System.Windows.VerticalAlignment.Center);
    public static T IsVisible<T>(this T el, bool isVisible) where T : Element =>
        el with { Modifiers = el.Modifiers with { Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed } };
    public static T GridCell<T>(this T el, int row, int column, int rowSpan = 1, int columnSpan = 1) where T : Element =>
        el.Grid(row, column, rowSpan, columnSpan);
    public static T Grid<T>(this T el, int row = 0, int column = 0, int rowSpan = 1, int columnSpan = 1) where T : Element =>
        (T)el.SetAttached(new GridAttached(row, column, rowSpan, columnSpan));
    public static T CanvasPosition<T>(this T el, double left, double top) where T : Element => el.Canvas(left, top);
    public static T Canvas<T>(this T el, double left = 0, double top = 0) where T : Element =>
        (T)el.SetAttached(new CanvasAttached(left, top));
    public static T Canvas<T>(this T el, double left, double top, double anchorX, double anchorY) where T : Element =>
        (T)el.SetAttached(new CanvasAttached(left, top) { AnchorX = anchorX, AnchorY = anchorY });
    public static StackElement Spacing(this StackElement el, double spacing) => el with { Spacing = spacing };
    public static T Margin<T>(this T el, Thickness thickness) where T : Element =>
        el with { Modifiers = el.Modifiers with { Margin = thickness } };
    public static T Width<T>(this T el, double width) where T : Element =>
        el with { Modifiers = el.Modifiers with { Width = width } };
    public static T Height<T>(this T el, double height) where T : Element =>
        el with { Modifiers = el.Modifiers with { Height = height } };
    public static T MinWidth<T>(this T el, double w) where T : Element =>
        el with { Modifiers = el.Modifiers with { MinWidth = w } };
    public static T MinHeight<T>(this T el, double h) where T : Element =>
        el with { Modifiers = el.Modifiers with { MinHeight = h } };
    public static T MaxWidth<T>(this T el, double w) where T : Element =>
        el with { Modifiers = el.Modifiers with { MaxWidth = w } };
    public static T MaxHeight<T>(this T el, double h) where T : Element =>
        el with { Modifiers = el.Modifiers with { MaxHeight = h } };
    public static T HorizontalAlignment<T>(this T el, HorizontalAlignment alignment) where T : Element =>
        el with { Modifiers = el.Modifiers with { HorizontalAlignment = alignment } };
    public static T VerticalAlignment<T>(this T el, VerticalAlignment alignment) where T : Element =>
        el with { Modifiers = el.Modifiers with { VerticalAlignment = alignment } };
    public static T Margin<T>(this T el, double uniform) where T : Element => el.Margin(new Thickness(uniform));
    public static T Margin<T>(this T el, double horizontal, double vertical) where T : Element =>
        el.Margin(new Thickness(horizontal, vertical, horizontal, vertical));
    public static T Margin<T>(this T el, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : Element =>
        el.Margin(new Thickness(left, top, right, bottom));
    public static T Padding<T>(this T el, double uniform) where T : Element => el.Padding(new Thickness(uniform));
    public static T Padding<T>(this T el, double horizontal, double vertical) where T : Element =>
        el.Padding(new Thickness(horizontal, vertical, horizontal, vertical));
    public static T Padding<T>(this T el, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : Element =>
        el.Padding(new Thickness(left, top, right, bottom));
    public static T BorderThickness<T>(this T el, double thickness) where T : Element => el.BorderThickness(new Thickness(thickness));
    public static T BorderThickness<T>(this T el, double horizontal, double vertical) where T : Element =>
        el.BorderThickness(new Thickness(horizontal, vertical, horizontal, vertical));
    public static T BorderThickness<T>(this T el, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : Element =>
        el.BorderThickness(new Thickness(left, top, right, bottom));
}
