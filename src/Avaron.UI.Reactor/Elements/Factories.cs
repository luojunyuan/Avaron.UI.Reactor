using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Factory methods for composing immutable WPF element trees.</summary>
public static class Factories
{
    public static TextBlockElement TextBlock(string content) => new(content);

    public static TextBlockElement Heading(string content) =>
        new(content, 28, FontWeights.Bold, TextWrapping: TextWrapping.Wrap)
        { HeadingLevel = AutomationHeadingLevel.Level1 };

    public static TextBlockElement SubHeading(string content) =>
        new(content, 20, FontWeights.SemiBold, TextWrapping: TextWrapping.Wrap)
        { HeadingLevel = AutomationHeadingLevel.Level2 };

    public static TextBlockElement Caption(string content) =>
        new(content, 12, TextWrapping: TextWrapping.Wrap);

    public static ButtonElement Button(string label, Action? onClick = null) => new(label, onClick);

    /// <summary>Embeds a propless class component without adding a WPF wrapper.</summary>
    public static ComponentElement Component<T>() where T : Component, new() =>
        new(typeof(T)) { Factory = static () => new T() };

    /// <summary>Embeds a typed-props class component without adding a WPF wrapper.</summary>
    public static ComponentElement<TProps> Component<T, TProps>(TProps props)
        where T : Component<TProps>, new() =>
        new(typeof(T), props) { Factory = static () => new T() };

    /// <summary>
    /// Creates a WPF text box.  An omitted <paramref name="value"/> leaves the
    /// native control's current text untouched on later renders; pass an
    /// explicit string (including <c>string.Empty</c>) to control the text.
    /// </summary>
    public static TextBoxElement TextBox(
        Optional<string> value = default,
        Action<string>? onChanged = null,
        string? placeholderText = null,
        string? header = null) =>
        new(value, onChanged, PlaceholderText: placeholderText, Header: header);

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
