using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Factory methods for composing immutable WPF element trees.</summary>
public static class Factories
{
    public static TextBlockElement TextBlock(string text) => new(text);

    public static TextBlockElement Heading(string text) =>
        new(text, 28, FontWeights.SemiBold, TextWrapping: TextWrapping.Wrap);

    public static TextBlockElement SubHeading(string text) =>
        new(text, 18, FontWeights.SemiBold, TextWrapping: TextWrapping.Wrap);

    public static TextBlockElement Caption(string text) =>
        new(text, 12, TextWrapping: TextWrapping.Wrap);

    public static ButtonElement Button(string text, Action? onClick = null) => new(text, onClick);

    public static TextBoxElement TextBox(string text = "", Action<string>? onTextChanged = null) =>
        new(text, onTextChanged);

    public static CheckBoxElement CheckBox(
        string text,
        bool? isChecked = false,
        Action<bool?>? onCheckedChanged = null) =>
        new(text, isChecked, onCheckedChanged);

    public static SliderElement Slider(
        double value = 0,
        double minimum = 0,
        double maximum = 100,
        Action<double>? onValueChanged = null) =>
        new(value, minimum, maximum, onValueChanged);

    public static ProgressBarElement ProgressBar(
        double value = 0,
        double minimum = 0,
        double maximum = 100,
        bool isIndeterminate = false) =>
        new(value, minimum, maximum, isIndeterminate);

    public static SeparatorElement Separator() => new();

    public static StackPanelElement VStack(params Element?[] children) =>
        VStack(12, children);

    public static StackPanelElement VStack(double spacing, params Element?[] children) =>
        new(Orientation.Vertical, KeepElements(children), spacing);

    public static StackPanelElement HStack(params Element?[] children) =>
        HStack(12, children);

    public static StackPanelElement HStack(double spacing, params Element?[] children) =>
        new(Orientation.Horizontal, KeepElements(children), spacing);

    public static GridElement Grid(
        IReadOnlyList<GridLength> columns,
        IReadOnlyList<GridLength> rows,
        params Element?[] children) =>
        new(KeepElements(children), columns, rows);

    public static BorderElement Border(
        Element? child,
        Brush? background = null,
        Brush? borderBrush = null,
        Thickness? borderThickness = null,
        CornerRadius? cornerRadius = null,
        Thickness? padding = null) =>
        new(child, background, borderBrush, borderThickness, cornerRadius, padding);

    public static ScrollViewerElement ScrollViewer(Element child) => new(child);

    private static IReadOnlyList<Element> KeepElements(IEnumerable<Element?> children) =>
        children.OfType<Element>().ToArray();
}
