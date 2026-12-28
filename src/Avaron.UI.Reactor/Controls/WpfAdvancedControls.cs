using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Shape metadata retained by the WPF color picker adapter.</summary>
public enum ColorSpectrumShape
{
    Box,
    Ring,
}

/// <summary>
/// WPF color picker adapter. WPF has no ColorPicker control, so a native TextBox
/// edits a CSS-style hexadecimal color while retaining the WinUI descriptor API.
/// </summary>
public sealed record ColorPickerElement(
    Optional<Color> Color = default,
    Action<Color>? OnColorChanged = null) : WpfControlElement<TextBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public bool IsAlphaEnabled { get; init; }
    public bool IsMoreButtonVisible { get; init; }
    public bool IsColorSpectrumVisible { get; init; } = true;
    public bool IsColorSliderVisible { get; init; } = true;
    public bool IsColorChannelTextInputVisible { get; init; } = true;
    public bool IsHexInputVisible { get; init; } = true;
    public ColorSpectrumShape ColorSpectrumShape { get; init; } = ColorSpectrumShape.Box;
    public int MinHue { get; init; }
    public int MaxHue { get; init; } = 359;
    public int MinSaturation { get; init; }
    public int MaxSaturation { get; init; } = 100;
    public int MinValue { get; init; }
    public int MaxValue { get; init; } = 100;
    public bool IsEnabled { get; init; } = true;
    public string? Header { get; init; }

    private protected override void AttachEvents(TextBox control, WpfControlState state)
    {
        TextChangedEventHandler changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not ColorPickerElement element ||
                !TryParseColor(control.Text, element.IsAlphaEnabled, out var color)) return;
            element.OnColorChanged?.Invoke(color);
        };
        control.TextChanged += changed;
        state.AddDetach(() => control.TextChanged -= changed);
    }

    private protected override void PatchControl(TextBox control, Element? previous, WpfControlState state)
    {
        var old = previous as ColorPickerElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        control.MaxLength = IsAlphaEnabled ? 9 : 7;
        if (Color.HasValue)
        {
            var text = FormatColor(Color.Value, IsAlphaEnabled);
            Set(control.Text, text, value => control.Text = value);
        }
        ApplyHintAndHeader(control, "Hex color", "Hex color", Header, old?.Header);
        AutomationProperties.SetHelpText(control, "Enter a hexadecimal color");
    }

    internal static string FormatColor(Color color, bool alpha) => alpha
        ? $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}"
        : $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    internal static bool TryParseColor(string text, bool alpha, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        if (value.StartsWith('#')) value = value[1..];
        if (value.Length == 3)
            value = string.Concat(value.SelectMany(static c => new[] { c, c }));
        if (value.Length == 6) value = "FF" + value;
        if (value.Length != 8 || !uint.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var argb))
            return false;
        var parsed = System.Windows.Media.Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        if (!alpha && parsed.A != byte.MaxValue) parsed.A = byte.MaxValue;
        color = parsed;
        return true;
    }
}

/// <summary>WPF slider based adapter for WinUI's RatingControl.</summary>
public sealed record RatingControlElement(
    Optional<double> Value = default,
    Action<double>? OnValueChanged = null) : WpfControlElement<Slider>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public int MaxRating { get; init; } = 5;
    public bool IsReadOnly { get; init; }
    public string? Caption { get; init; }
    public double PlaceholderValue { get; init; } = -1;
    public int InitialSetValue { get; init; } = 1;
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(Slider control, WpfControlState state)
    {
        RoutedPropertyChangedEventHandler<double> changed = (_, args) =>
        {
            if (!state.IsPatching && state.Current is RatingControlElement element)
                element.OnValueChanged?.Invoke(args.NewValue);
        };
        control.ValueChanged += changed;
        state.AddDetach(() => control.ValueChanged -= changed);
    }

    private protected override void PatchControl(Slider control, Element? previous, WpfControlState state)
    {
        var old = previous as RatingControlElement;
        var max = Math.Max(1, MaxRating);
        Set(control.Minimum, 0, value => control.Minimum = value);
        Set(control.Maximum, max, value => control.Maximum = value);
        Set(control.TickFrequency, 1, value => control.TickFrequency = value);
        Set(control.IsSnapToTickEnabled, true, value => control.IsSnapToTickEnabled = value);
        Set(control.IsEnabled, IsEnabled && !IsReadOnly, value => control.IsEnabled = value);
        if (Value.HasValue)
            Set(control.Value, Math.Clamp(Value.Value, 0, max), value => control.Value = value);
        else if (old is null && PlaceholderValue >= 0)
            Set(control.Value, Math.Clamp(PlaceholderValue, 0, max), value => control.Value = value);
        ApplyHintAndHeader(control, Caption, old?.Caption, Caption, old?.Caption);
    }
}

/// <summary>WPF RichTextBox adapter for WinUI's RichEditBox.</summary>
public sealed record RichEditBoxElement(Optional<string> Text = default) : WpfControlElement<RichTextBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public bool IsReadOnly { get; init; }
    public string? Header { get; init; }
    public string? PlaceholderText { get; init; }
    public Action<string>? OnTextChanged { get; init; }
    public bool? IsSpellCheckEnabled { get; init; }
    public int MaxLength { get; init; }
    public TextWrapping TextWrapping { get; init; } = TextWrapping.Wrap;
    public bool AcceptsReturn { get; init; } = true;
    internal Brush? SelectionBrush { get; init; }
    public SolidColorBrush? SelectionHighlightColor
    {
        get => SelectionBrush as SolidColorBrush;
        init => SelectionBrush = value;
    }

    private protected override void AttachEvents(RichTextBox control, WpfControlState state)
    {
        TextChangedEventHandler changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not RichEditBoxElement element) return;
            var text = ReadText(control);
            if (element.MaxLength > 0 && text.Length > element.MaxLength)
            {
                state.IsPatching = true;
                try { WriteText(control, text[..element.MaxLength]); }
                finally { state.IsPatching = false; }
                text = text[..element.MaxLength];
            }
            element.OnTextChanged?.Invoke(text);
        };
        control.TextChanged += changed;
        state.AddDetach(() => control.TextChanged -= changed);
    }

    private protected override void PatchControl(RichTextBox control, Element? previous, WpfControlState state)
    {
        var old = previous as RichEditBoxElement;
        Set(control.IsReadOnly, IsReadOnly, value => control.IsReadOnly = value);
        Set(control.AcceptsReturn, AcceptsReturn, value => control.AcceptsReturn = value);
        // RichTextBox wraps through its FlowDocument. The descriptor retains
        // TextWrapping for API parity; WPF's document wraps by default.
        if (IsSpellCheckEnabled is bool spell)
            SpellCheck.SetIsEnabled(control, spell);
        else if (old?.IsSpellCheckEnabled is not null)
            control.ClearValue(SpellCheck.IsEnabledProperty);
        if (SelectionBrush is not null)
            control.SelectionBrush = SelectionBrush;
        else if (old?.SelectionBrush is not null)
            control.ClearValue(TextBoxBase.SelectionBrushProperty);
        if (Text.HasValue)
        {
            var text = Text.GetValueOrDefault() ?? string.Empty;
            if (!StringComparer.Ordinal.Equals(ReadText(control), text)) WriteText(control, text);
        }
        ApplyHintAndHeader(control, PlaceholderText, old?.PlaceholderText, Header, old?.Header);
    }

    private static string ReadText(RichTextBox control)
    {
        var text = new TextRange(control.Document.ContentStart, control.Document.ContentEnd).Text;
        return text.TrimEnd('\r', '\n');
    }

    private static void WriteText(RichTextBox control, string text)
    {
        new TextRange(control.Document.ContentStart, control.Document.ContentEnd).Text = text;
    }
}

/// <summary>ScrollBar based approximation of WinUI's AnnotatedScrollBar.</summary>
public sealed record AnnotatedScrollBarElement() : WpfControlElement<ScrollBar>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Orientation Orientation { get; init; } = Orientation.Vertical;
    public double Minimum { get; init; }
    public double Maximum { get; init; } = 100;
    public double Value { get; init; }
    public double ViewportSize { get; init; }
    public double SmallChange { get; init; } = 1;
    public double LargeChange { get; init; } = 10;
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(ScrollBar control, WpfControlState state) { }

    private protected override void PatchControl(ScrollBar control, Element? previous, WpfControlState state)
    {
        Set(control.Orientation, Orientation, value => control.Orientation = value);
        Set(control.Minimum, Minimum, value => control.Minimum = value);
        Set(control.Maximum, Math.Max(Minimum, Maximum), value => control.Maximum = value);
        Set(control.ViewportSize, Math.Max(0, ViewportSize), value => control.ViewportSize = value);
        Set(control.SmallChange, Math.Max(0, SmallChange), value => control.SmallChange = value);
        Set(control.LargeChange, Math.Max(0, LargeChange), value => control.LargeChange = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        Set(control.Value, Math.Clamp(Value, control.Minimum, control.Maximum), value => control.Value = value);
    }
}

public static partial class Factories
{
    public static ColorPickerElement ColorPicker(Optional<Color> color = default, Action<Color>? onColorChanged = null) =>
        new(color, onColorChanged);

    public static RatingControlElement RatingControl(Optional<double> value = default, Action<double>? onValueChanged = null) =>
        new(value, onValueChanged);

    public static RichEditBoxElement RichEditBox(Optional<string> text = default, Action<string>? onTextChanged = null) =>
        new(text) { OnTextChanged = onTextChanged };

    public static AnnotatedScrollBarElement AnnotatedScrollBar() => new();
}

public static partial class ElementExtensions
{
    public static ColorPickerElement ColorChanged(this ColorPickerElement element, Action<Color>? handler) =>
        element with { OnColorChanged = handler };
    public static ColorPickerElement AlphaEnabled(this ColorPickerElement element, bool enabled = true) =>
        element with { IsAlphaEnabled = enabled };
    public static ColorPickerElement MoreButtonVisible(this ColorPickerElement element, bool visible = true) =>
        element with { IsMoreButtonVisible = visible };
    public static ColorPickerElement ColorSpectrumVisible(this ColorPickerElement element, bool visible = true) =>
        element with { IsColorSpectrumVisible = visible };
    public static ColorPickerElement ColorSliderVisible(this ColorPickerElement element) =>
        element.ColorSliderVisible(true);
    public static ColorPickerElement ColorSliderVisible(this ColorPickerElement element, bool visible) =>
        element with { IsColorSliderVisible = visible };
    public static ColorPickerElement ColorChannelTextInputVisible(this ColorPickerElement element) =>
        element.ColorChannelTextInputVisible(true);
    public static ColorPickerElement ColorChannelTextInputVisible(this ColorPickerElement element, bool visible) =>
        element with { IsColorChannelTextInputVisible = visible };
    public static ColorPickerElement HexInputVisible(this ColorPickerElement element) =>
        element.HexInputVisible(true);
    public static ColorPickerElement HexInputVisible(this ColorPickerElement element, bool visible) =>
        element with { IsHexInputVisible = visible };
    public static ColorPickerElement ColorSpectrumShape(this ColorPickerElement element, ColorSpectrumShape shape) =>
        element with { ColorSpectrumShape = shape };
    public static ColorPickerElement HueRange(this ColorPickerElement element, int minHue, int maxHue) =>
        element with { MinHue = minHue, MaxHue = maxHue };
    public static ColorPickerElement SaturationRange(this ColorPickerElement element, int minSaturation, int maxSaturation) =>
        element with { MinSaturation = minSaturation, MaxSaturation = maxSaturation };
    public static ColorPickerElement ValueRange(this ColorPickerElement element, int minValue, int maxValue) =>
        element with { MinValue = minValue, MaxValue = maxValue };
    public static ColorPickerElement IsEnabled(this ColorPickerElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };
    public static ColorPickerElement Set(this ColorPickerElement element, Action<TextBox> configure) =>
        element.ConfigureNative(control => configure((TextBox)control));

    public static RatingControlElement ValueChanged(this RatingControlElement element, Action<double>? handler) =>
        element with { OnValueChanged = handler };
    public static RatingControlElement MaxRating(this RatingControlElement element, int max) =>
        element with { MaxRating = max };
    public static RatingControlElement IsReadOnly(this RatingControlElement element, bool readOnly = true) =>
        element with { IsReadOnly = readOnly };
    public static RatingControlElement Caption(this RatingControlElement element, string caption) =>
        element with { Caption = caption };
    public static RatingControlElement PlaceholderValue(this RatingControlElement element, double value) =>
        element with { PlaceholderValue = value };
    public static RatingControlElement InitialSetValue(this RatingControlElement element, int value) =>
        element with { InitialSetValue = value };
    public static RatingControlElement IsEnabled(this RatingControlElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };
    public static RatingControlElement Set(this RatingControlElement element, Action<Slider> configure) =>
        element.ConfigureNative(control => configure((Slider)control));

    public static RichEditBoxElement TextChanged(this RichEditBoxElement element, Action<string>? handler) =>
        element with { OnTextChanged = handler };
    public static RichEditBoxElement IsReadOnly(this RichEditBoxElement element, bool readOnly = true) =>
        element with { IsReadOnly = readOnly };
    public static RichEditBoxElement Header(this RichEditBoxElement element, string header) =>
        element with { Header = header };
    public static RichEditBoxElement PlaceholderText(this RichEditBoxElement element, string text) =>
        element with { PlaceholderText = text };
    public static RichEditBoxElement IsSpellCheckEnabled(this RichEditBoxElement element, bool enabled = true) =>
        element with { IsSpellCheckEnabled = enabled };
    public static RichEditBoxElement MaxLength(this RichEditBoxElement element, int maxLength) =>
        element with { MaxLength = maxLength };
    public static RichEditBoxElement TextWrapping(this RichEditBoxElement element, TextWrapping wrapping = System.Windows.TextWrapping.Wrap) =>
        element with { TextWrapping = wrapping };
    public static RichEditBoxElement AcceptsReturn(this RichEditBoxElement element, bool accepts = true) =>
        element with { AcceptsReturn = accepts };
    public static RichEditBoxElement SelectionHighlightColor(this RichEditBoxElement element, Brush brush) =>
        element with { SelectionBrush = brush };
    public static RichEditBoxElement SelectionHighlightColor(this RichEditBoxElement element, SolidColorBrush brush) =>
        element with { SelectionHighlightColor = brush };
    public static RichEditBoxElement Set(this RichEditBoxElement element, Action<RichTextBox> configure) =>
        element.ConfigureNative(control => configure((RichTextBox)control));

    public static AnnotatedScrollBarElement Orientation(this AnnotatedScrollBarElement element, Orientation orientation) =>
        element with { Orientation = orientation };
    public static AnnotatedScrollBarElement Minimum(this AnnotatedScrollBarElement element, double minimum) =>
        element with { Minimum = minimum };
    public static AnnotatedScrollBarElement Maximum(this AnnotatedScrollBarElement element, double maximum) =>
        element with { Maximum = maximum };
    public static AnnotatedScrollBarElement Value(this AnnotatedScrollBarElement element, double value) =>
        element with { Value = value };
    public static AnnotatedScrollBarElement ViewportSize(this AnnotatedScrollBarElement element, double size) =>
        element with { ViewportSize = size };
    public static AnnotatedScrollBarElement Set(this AnnotatedScrollBarElement element, Action<ScrollBar> configure) =>
        element.ConfigureNative(control => configure((ScrollBar)control));
}
