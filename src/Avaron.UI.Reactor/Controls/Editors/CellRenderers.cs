using System.Globalization;
using System.Windows.Media;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;
using static Avaron.UI.Reactor.Theme;

namespace Avaron.UI.Reactor.Controls;

/// <summary>Read-mode cell renderers paired with <see cref="Editors"/>.</summary>
public static class CellRenderers
{
    public static Func<object, Element> Text(string? format = null)
        => value => TextBlock(FormatValue(value, format));

    public static Func<object, Element> CheckMark()
        => value =>
        {
            var checkedValue = value is bool b && b;
            return TextBlock(checkedValue ? "\u2713" : string.Empty)
                .Foreground(checkedValue ? SystemSuccess : DisabledText)
                .FontSize(16);
        };

    public static Func<object, Element> ToggleIndicator()
        => value =>
        {
            var on = value is bool b && b;
            return Border(TextBlock(on ? "ON" : "OFF")
                    .Foreground(on ? Ref("TextOnAccentFillColorPrimaryBrush") : SecondaryText)
                    .FontSize(10))
                .Background(on ? SystemSuccess : ControlFillSecondary)
                .CornerRadius(8)
                .Padding(horizontal: 6, vertical: 2)
                .HAlign(System.Windows.HorizontalAlignment.Left)
                .VAlign(System.Windows.VerticalAlignment.Center);
        };

    public static Func<object, Element> Number(string? format = null)
        => value => TextBlock(FormatValue(value, format))
            .TextAlignment(System.Windows.TextAlignment.Right)
            .HAlign(System.Windows.HorizontalAlignment.Stretch);

    public static Func<object, Element> Date(string format = "d")
        => value => TextBlock(FormatValue(value, format));

    public static Func<object, Element> Time(string format = "t")
        => value => TextBlock(FormatValue(value, format));

    public static Func<object, Element> Hyperlink(string? displayTextFormat = null)
        => value =>
        {
            if (value is Uri uri)
                return HyperlinkButton(
                    displayTextFormat is null ? uri.ToString() : string.Format(displayTextFormat, uri),
                    navigateUri: uri).TextLink();

            var text = value?.ToString() ?? string.Empty;
            return Uri.TryCreate(text, UriKind.Absolute, out var parsed)
                ? HyperlinkButton(text, navigateUri: parsed).TextLink()
                : TextBlock(text);
        };

    public static Func<object, Element> ColorSwatch()
        => value =>
        {
            var color = value is Color c ? c : Colors.Transparent;
            return HStack(6,
                Border(Empty()).Background($"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}")
                    .Width(16).Height(16).CornerRadius(3).WithBorder(ControlStroke, 1),
                TextBlock($"#{color.R:X2}{color.G:X2}{color.B:X2}")
                    .FontSize(11).Foreground(SecondaryText));
        };

    public static Func<object, Element> Enum()
        => value => TextBlock(value?.ToString() ?? string.Empty);

    private static string FormatValue(object? value, string? format)
    {
        if (value is null) return string.Empty;
        if (format is not null && value is IFormattable formattable)
            return formattable.ToString(format, CultureInfo.CurrentCulture) ?? string.Empty;
        return value.ToString() ?? string.Empty;
    }
}
