using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

// These members mirror the preview.19 TextBlock descriptor that WPF does not
// provide on the primary compatibility constructor.  The legacy constructor
// keeps its concrete defaults for existing WPF callers; optional descriptor
// state is applied by the reconciler when present.
public sealed partial record TextBlockElement
{
    public FontFamily? FontFamily { get; init; }
    public FontStyle? FontStyle { get; init; }
    public HorizontalAlignment? HorizontalAlignment { get; init; }
    public TextDecorationCollection? TextDecorations { get; init; }
    public TextTrimming? TextTrimming { get; init; }
    public bool? IsTextSelectionEnabled { get; init; }
    public double? LineHeight { get; init; }
    public int CharacterSpacing { get; init; }
    public int MaxLines { get; init; }
}

public static partial class ElementExtensions
{
    public static TextBlockElement TextDecorations(this TextBlockElement element,
        TextDecorationCollection decorations) => element with { TextDecorations = decorations };
}
