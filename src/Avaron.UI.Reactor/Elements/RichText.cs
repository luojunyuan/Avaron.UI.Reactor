using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public abstract record RichTextInline
{
    public Brush? Foreground { get; init; }
    public FontFamily? FontFamily { get; init; }
    public FontWeight? FontWeight { get; init; }
    public FontStyle? FontStyle { get; init; }
    public FontStretch? FontStretch { get; init; }
    public double? FontSize { get; init; }
    public TextDecorationCollection? TextDecorations { get; init; }
}

public sealed record RichTextRun(string Text) : RichTextInline;
public sealed record RichTextLineBreak : RichTextInline;
public sealed record RichTextHyperlink(string Text, Uri? NavigateUri) : RichTextInline
{
    public Action? OnClick { get; init; }
}
public sealed record RichTextInlineUIContainer : RichTextInline
{
    public Element? Child { get; init; }
    public Func<FrameworkElement>? Factory { get; init; }
}
public sealed record RichTextParagraph(RichTextInline[] Inlines)
{
    public Brush? Foreground { get; init; }
    public FontWeight? FontWeight { get; init; }
    public FontStyle? FontStyle { get; init; }
    public FontStretch? FontStretch { get; init; }
    public double? FontSize { get; init; }
}

public sealed record RichTextBlockElement(string Text) : WpfElement, IChildPresenter
{
    public RichTextParagraph[]? Paragraphs { get; init; }
    public double? TextIndent { get; init; }
    public override IReadOnlyList<Element> Children => Paragraphs is null ? [] :
        Paragraphs.SelectMany(p => p.Inlines).OfType<RichTextInlineUIContainer>()
            .Select(c => c.Child ?? Factories.XamlHost(c.Factory ?? throw new InvalidOperationException("Missing inline child.")))
            .ToArray();
    internal override FrameworkElement Create() => new TextBlock { TextWrapping = TextWrapping.Wrap };
    internal override void Patch(FrameworkElement control, Element? previous) => Clear((TextBlock)control);
    internal override void Release(FrameworkElement control) => Clear((TextBlock)control);
    private static void Clear(TextBlock target)
    {
        foreach (var container in target.Inlines.OfType<InlineUIContainer>().ToArray())
            container.Child = null;
        target.Inlines.Clear();
    }

    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children)
    {
        var target = (TextBlock)control;
        if (Paragraphs == null) { target.Text = Text; return; }
        Clear(target);
        int next = 0;
        for (int i = 0; i < Paragraphs.Length; i++)
        {
            if (i > 0) target.Inlines.Add(new LineBreak());
            var paragraph = Paragraphs[i];
            if (TextIndent is > 0) target.Inlines.Add(new InlineUIContainer(new Border { Width = TextIndent.Value }));
            foreach (var item in paragraph.Inlines)
            {
                Inline inline = item switch
                {
                    RichTextLineBreak => new LineBreak(),
                    RichTextRun text => new Run(text.Text),
                    RichTextHyperlink link => Link(link),
                    RichTextInlineUIContainer => new InlineUIContainer(children[next++]),
                    _ => throw new ArgumentException($"Unsupported inline type {item.GetType()}")
                };
                if ((item.Foreground ?? paragraph.Foreground) is { } brush) inline.Foreground = brush;
                if (item.FontFamily is { } family) inline.FontFamily = family;
                if ((item.FontSize ?? paragraph.FontSize) is { } size) inline.FontSize = size;
                if ((item.FontWeight ?? paragraph.FontWeight) is { } weight) inline.FontWeight = weight;
                if ((item.FontStyle ?? paragraph.FontStyle) is { } style) inline.FontStyle = style;
                if ((item.FontStretch ?? paragraph.FontStretch) is { } stretch) inline.FontStretch = stretch;
                if (item.TextDecorations is { } decorations) inline.TextDecorations = decorations;
                target.Inlines.Add(inline);
            }
        }
    }

    private static Hyperlink Link(RichTextHyperlink link)
    {
        var result = new Hyperlink(new Run(link.Text)) { NavigateUri = link.NavigateUri };
        if (link.OnClick is { } click) result.Click += (_, _) => click();
        return result;
    }
}

public static partial class Factories
{
    public static RichTextRun Run(string text) => new(text);
    public static RichTextHyperlink Hyperlink(string text, Action onClick) => new(text, null) { OnClick = onClick };
    public static RichTextHyperlink Hyperlink(string text, Uri navigateUri) => new(text, navigateUri);
    public static RichTextInlineUIContainer InlineUI(Element child) => new() { Child = child };
    public static RichTextInlineUIContainer InlineUI(Func<FrameworkElement> factory) => new() { Factory = factory };
    public static RichTextParagraph Paragraph(params RichTextInline[] inlines) => new(inlines);
    public static RichTextBlockElement RichTextBlock(string text) => new(text);
    public static RichTextBlockElement RichTextBlock(params RichTextParagraph[] paragraphs) => new("") { Paragraphs = paragraphs };
}

public static partial class ElementExtensions
{
    public static RichTextBlockElement FontFamily(this RichTextBlockElement el, string family) => el.FontFamily(new FontFamily(family));
    public static RichTextBlockElement Foreground(this RichTextBlockElement el, string color) => el.Foreground(ParseBrush(color));
    public static RichTextBlockElement TextIndent(this RichTextBlockElement el, double indent) => el with { TextIndent = indent };
    public static RichTextBlockElement Set(this RichTextBlockElement el, Action<TextBlock> configure) =>
        el.ConfigureNative(c => configure((TextBlock)c));
    public static RichTextBlockElement FontFamily(this RichTextBlockElement el, FontFamily family) =>
        el.Local(TextBlock.FontFamilyProperty, family);
    public static RichTextBlockElement FontStretch(this RichTextBlockElement el, FontStretch stretch) =>
        el.Local(TextBlock.FontStretchProperty, stretch);
    public static RichTextBlockElement FontStyle(this RichTextBlockElement el, FontStyle style) =>
        el.Local(TextBlock.FontStyleProperty, style);
    public static RichTextBlockElement FontWeight(this RichTextBlockElement el, FontWeight weight) =>
        el.Local(TextBlock.FontWeightProperty, weight);
    public static RichTextBlockElement FontSize(this RichTextBlockElement el, double size) =>
        el.Local(TextBlock.FontSizeProperty, size);
    public static RichTextBlockElement Foreground(this RichTextBlockElement el, Brush brush) =>
        el.Local(TextBlock.ForegroundProperty, brush);
    public static RichTextBlockElement TextAlignment(this RichTextBlockElement el, TextAlignment alignment) =>
        el.Local(TextBlock.TextAlignmentProperty, alignment);
    public static RichTextBlockElement HorizontalTextAlignment(this RichTextBlockElement el, TextAlignment alignment) =>
        el.Local(TextBlock.TextAlignmentProperty, alignment);
    public static RichTextBlockElement LineHeight(this RichTextBlockElement el, double height) =>
        el.Local(TextBlock.LineHeightProperty, height);
    public static RichTextBlockElement LineStackingStrategy(this RichTextBlockElement el, LineStackingStrategy strategy) =>
        el.Local(TextBlock.LineStackingStrategyProperty, strategy);
    public static RichTextBlockElement TextTrimming(this RichTextBlockElement el, TextTrimming trimming) =>
        el.Local(TextBlock.TextTrimmingProperty, trimming);
    public static RichTextBlockElement TextDecorations(this RichTextBlockElement el, TextDecorationCollection decorations) =>
        el.Local(TextBlock.TextDecorationsProperty, decorations);
}
