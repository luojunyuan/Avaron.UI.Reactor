namespace Avaron.UI.Reactor;

/// <summary>Fluent input formatting and masking modifiers for a WPF TextBox.</summary>
public static partial class ElementExtensions
{
    public static TextBoxElement Formatter(this TextBoxElement element, InputFormatter formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        return element with { FormatterPipeline = new FormatterPipeline(formatter) };
    }

    public static TextBoxElement Formatter(this TextBoxElement element, FormatterPipeline pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        return element with { FormatterPipeline = pipeline };
    }

    public static TextBoxElement InputFormatter(this TextBoxElement element, InputFormatter formatter) =>
        element.Formatter(formatter);

    public static TextBoxElement InputFormatter(this TextBoxElement element, FormatterPipeline pipeline) =>
        element.Formatter(pipeline);

    public static TextBoxElement Mask(this TextBoxElement element, MaskEngine mask, char placeholder = '_')
    {
        ArgumentNullException.ThrowIfNull(mask);
        return element with { MaskEngine = mask, MaskPlaceholder = placeholder };
    }

    public static TextBoxElement Mask(this TextBoxElement element, string mask, char placeholder = '_') =>
        element.Mask(new MaskEngine(mask), placeholder);

    public static MaskedTextBoxElement Changed(this MaskedTextBoxElement element, Action<string>? handler) =>
        element with { OnChanged = handler };
}
