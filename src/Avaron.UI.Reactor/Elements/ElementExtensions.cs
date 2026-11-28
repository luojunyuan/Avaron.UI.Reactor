using System.Windows;
using System.Runtime.CompilerServices;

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

    public static Element WithKey(this Element element, string key) =>
        element with { Key = key };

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
