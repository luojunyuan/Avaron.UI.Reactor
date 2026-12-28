using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

// Optional descriptor state is applied and cleared by the WPF renderer.
public sealed partial record TextBlockElement
{
    public FontFamily? FontFamily { get; init; }
    public FontStyle? FontStyle { get; init; }
    public HorizontalAlignment? HorizontalAlignment { get; init; }
    public Typography.TextDecorations TextDecorations { get; init; }
    public TextTrimming? TextTrimming { get; init; }
    public bool? IsTextSelectionEnabled { get; init; }
    public double? LineHeight { get; init; }
    public int CharacterSpacing { get; init; }
    public int MaxLines { get; init; }
}

public static partial class ElementExtensions
{
    public static TextBlockElement TextDecorations(this TextBlockElement element,
        Typography.TextDecorations decorations) => element with { TextDecorations = decorations };
    public static TextBlockElement TextDecorations(this TextBlockElement element,
        TextDecorationCollection decorations) => element with { TextDecorations = decorations };
}
