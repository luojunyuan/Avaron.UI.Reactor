using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Factory methods for composing immutable WPF element trees.</summary>
public static partial class Factories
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

    public static ButtonElement Button(Element content, Action? onClick = null) =>
        new("", onClick) { ContentElement = content ?? throw new ArgumentNullException(nameof(content)) };

    /// <summary>Embeds a propless class component without adding a WPF wrapper.</summary>
    public static ComponentElement Component<T>() where T : Component, new() =>
        new(typeof(T)) { ComponentFactory = static () => new T() };

    /// <summary>Embeds a typed-props class component without adding a WPF wrapper.</summary>
    public static ComponentElement<TProps> Component<T, TProps>(TProps props)
        where T : Component<TProps>, new() =>
        new(typeof(T), props) { ComponentFactory = static () => new T() };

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
        new(value, onChanged, placeholderText) { Header = header };

    public static CheckBoxElement CheckBox(
        string text,
        bool? isChecked = false,
        Action<bool?>? onCheckedChanged = null) =>
        new(text, isChecked, onCheckedChanged);

    public static CheckBoxElement CheckBox(Optional<bool?> isChecked = default,
        Action<bool>? onIsCheckedChanged = null, string? label = null) =>
        new(isChecked, onIsCheckedChanged, label);

    public static CheckBoxElement CheckBox(Optional<bool?> isChecked, Action<bool>? onIsCheckedChanged,
        Element content) => new(isChecked, onIsCheckedChanged) { ContentElement = content };

    public static CheckBoxElement ThreeStateCheckBox(Optional<bool?> checkedState = default,
        Action<bool?>? onCheckedStateChanged = null, string? label = null) =>
        new(checkedState, Label: label)
        {
            IsThreeState = true,
            CheckedState = checkedState.GetValueOrDefault(),
            OnCheckedStateChanged = onCheckedStateChanged
        };

    public static CheckBoxElement ThreeStateCheckBox(Optional<bool?> checkedState,
        Action<bool?>? onCheckedStateChanged, Element content) =>
        ThreeStateCheckBox(checkedState, onCheckedStateChanged) with { ContentElement = content };

    public static SliderElement Slider(
        Optional<double> value = default,
        double min = 0,
        double max = 100,
        Action<double>? onValueChanged = null) =>
        new(value, min, max, onValueChanged);

    public static ProgressBarElement ProgressBar(
        double value = 0,
        double minimum = 0,
        double maximum = 100,
        bool isIndeterminate = false) =>
        new(value, minimum, maximum, isIndeterminate);

    public static SeparatorElement Separator() => new();

    public static StackElement VStack(params Element?[] children) =>
        VStack(8, children);

    public static StackElement VStack(double spacing, params Element?[] children) =>
        new(Orientation.Vertical, KeepElements(children), spacing);

    public static StackElement HStack(params Element?[] children) =>
        HStack(8, children);

    public static StackElement HStack(double spacing, params Element?[] children) =>
        new(Orientation.Horizontal, KeepElements(children), spacing);

    public static GridElement Grid(
        IReadOnlyList<GridLength> columns,
        IReadOnlyList<GridLength> rows,
        params Element?[] children) =>
        new(KeepElements(children), columns, rows);

    public static BorderElement Border(Element? child) => new(child);

    public static BorderElement Border(
        Element? child,
        Brush? background = null,
        Brush? borderBrush = null,
        Thickness? borderThickness = null,
        CornerRadius? cornerRadius = null,
        Thickness? padding = null) =>
        new(child, background, borderBrush, borderThickness, cornerRadius, padding);

    public static ScrollViewerElement ScrollViewer(Element child) => new(child);

    internal static Element[] KeepElements(IEnumerable<Element?> children)
    {
        var result = new List<Element>();
        foreach (var child in children)
            if (child is GroupElement group) result.AddRange(group.Children);
            else if (child is not (null or EmptyElement)) result.Add(child);
        return result.ToArray();
    }
}
