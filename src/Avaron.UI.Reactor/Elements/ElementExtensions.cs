using System.Windows;
using System.Runtime.CompilerServices;
using Avaron.UI.Reactor.Hooks;

namespace Avaron.UI.Reactor;

/// <summary>Fluent modifiers for immutable WPF element records.</summary>
public static class ElementExtensions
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

    public static Element Margin(this Element element, double all) =>
        element.Margin(new Thickness(all));

    public static Element Margin(this Element element, Thickness margin) =>
        element with { Modifiers = element.Modifiers with { Margin = margin } };

    public static Element Width(this Element element, double width) =>
        element with { Modifiers = element.Modifiers with { Width = width } };

    public static Element Height(this Element element, double height) =>
        element with { Modifiers = element.Modifiers with { Height = height } };

    public static Element MinWidth(this Element element, double minWidth) =>
        element with { Modifiers = element.Modifiers with { MinWidth = minWidth } };

    public static Element MinHeight(this Element element, double minHeight) =>
        element with { Modifiers = element.Modifiers with { MinHeight = minHeight } };

    public static Element MaxWidth(this Element element, double maxWidth) =>
        element with { Modifiers = element.Modifiers with { MaxWidth = maxWidth } };

    public static Element MaxHeight(this Element element, double maxHeight) =>
        element with { Modifiers = element.Modifiers with { MaxHeight = maxHeight } };

    public static Element HorizontalAlignment(this Element element, HorizontalAlignment alignment) =>
        element with { Modifiers = element.Modifiers with { HorizontalAlignment = alignment } };

    public static Element VerticalAlignment(this Element element, VerticalAlignment alignment) =>
        element with { Modifiers = element.Modifiers with { VerticalAlignment = alignment } };

    public static Element IsVisible(this Element element, bool isVisible) =>
        element with { Modifiers = element.Modifiers with { Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed } };

    public static Element GridCell(
        this Element element,
        int row,
        int column,
        int rowSpan = 1,
        int columnSpan = 1) =>
        element with
        {
            GridRow = row,
            GridColumn = column,
            RowSpan = rowSpan,
            ColumnSpan = columnSpan
        };

    public static Element CanvasPosition(this Element element, double left, double top) =>
        element with { CanvasLeft = left, CanvasTop = top };
}
