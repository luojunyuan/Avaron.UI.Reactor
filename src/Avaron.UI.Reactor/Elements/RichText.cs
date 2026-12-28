using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Typed inline content used by <see cref="RichTextBlockElement"/>.</summary>
public abstract record RichTextInline
{
    public Brush? Foreground { get; init; }
    public string? FontFamily { get; init; }
    public FontWeight? FontWeight { get; init; }
    public FontStyle? FontStyle { get; init; }
    public FontStretch? FontStretch { get; init; }
    public double? FontSize { get; init; }
    public Typography.TextDecorations? TextDecorations { get; init; }
    public bool? IsTextScaleFactorEnabled { get; init; }
    public int? CharacterSpacing { get; init; }
    public string? Language { get; init; }
}

public sealed record RichTextRun(string Text) : RichTextInline
{
    public FlowDirection? FlowDirection { get; init; }
    public bool IsBold { get; init; }
    public bool IsItalic { get; init; }
    public bool IsStrikethrough { get; init; }
}

public sealed record RichTextLineBreak : RichTextInline;

public sealed record RichTextHyperlink(string Text, Uri? NavigateUri) : RichTextInline
{
    public Action? OnClick { get; init; }
    public UnderlineStyle? UnderlineStyle { get; init; }
    public bool? IsTabStop { get; init; }
    public int? TabIndex { get; init; }
}

public sealed record RichTextInlineUIContainer : RichTextInline
{
    public Element? Child { get; init; }
    public Func<FrameworkElement>? Factory { get; init; }
}

public sealed record RichTextParagraph(RichTextInline[] Inlines)
{
    public Thickness? Margin { get; init; }
    public double? TextIndent { get; init; }
    public TextAlignment? TextAlignment { get; init; }
    public TextAlignment? HorizontalTextAlignment { get; init; }
    public double? LineHeight { get; init; }
    public LineStackingStrategy? LineStackingStrategy { get; init; }
    public Brush? Foreground { get; init; }
    public FontWeight? FontWeight { get; init; }
    public FontStyle? FontStyle { get; init; }
    public FontStretch? FontStretch { get; init; }
    public double? FontSize { get; init; }
    public string? FontFamily { get; init; }
    public int? CharacterSpacing { get; init; }
    public Typography.TextDecorations? TextDecorations { get; init; }
    public bool? IsTextScaleFactorEnabled { get; init; }
    public string? Language { get; init; }
}

/// <summary>
/// WPF rendering of the preview.19 RichTextBlock descriptor. WPF has no
/// RichTextBlock peer, so the visual is a TextBlock whose Inline collection is
/// rebuilt from the immutable paragraphs. Inline UI children remain ordinary
/// Reactor children and are reconciled before this presenter runs.
/// </summary>
public sealed record RichTextBlockElement(string Text) : WpfElement, IChildPresenter
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Brush? Foreground { get; init; }
    public FontFamily? FontFamily { get; init; }
    public FontWeight? FontWeight { get; init; }
    public FontStyle? FontStyle { get; init; }
    public FontStretch? FontStretch { get; init; }
    public double? FontSize { get; init; }
    public RichTextParagraph[]? Paragraphs { get; init; }
    public bool IsTextSelectionEnabled { get; init; }
    public TextWrapping? TextWrapping { get; init; }
    public int MaxLines { get; init; }
    public double? LineHeight { get; init; }
    public TextAlignment? TextAlignment { get; init; }
    public TextAlignment? HorizontalTextAlignment { get; init; }
    public TextTrimming? TextTrimming { get; init; }
    public int CharacterSpacing { get; init; }
    public Typography.TextDecorations? TextDecorations { get; init; }
    public LineStackingStrategy? LineStackingStrategy { get; init; }
    public double? TextIndent { get; init; }
    public TextLineBounds? TextLineBounds { get; init; }
    public TextReadingOrder? TextReadingOrder { get; init; }
    public bool? IsTextScaleFactorEnabled { get; init; }
    public bool? IsColorFontEnabled { get; init; }
    public OpticalMarginAlignment? OpticalMarginAlignment { get; init; }
    internal Brush? SelectionBrush { get; init; }
    public SolidColorBrush? SelectionHighlightColor
    {
        get => SelectionBrush as SolidColorBrush;
        init => SelectionBrush = value;
    }

    public override IReadOnlyList<Element> Children
    {
        get
        {
            if (Paragraphs is null)
                return [];

            var result = new List<Element>();
            foreach (var inline in Paragraphs.SelectMany(static p => p.Inlines)
                         .OfType<RichTextInlineUIContainer>())
            {
                if (inline.Child is { } child)
                {
                    result.Add(child);
                    continue;
                }

                if (inline.Factory is { } factory)
                {
                    // XamlHost invokes the factory during Create. Wrap it so a
                    // faulty escape-hatch factory produces an empty inline,
                    // matching the WinUI route-B behavior instead of aborting
                    // the whole tree reconciliation.
                    result.Add(Factories.XamlHost(() =>
                    {
                        try { return factory() ?? new Border(); }
                        catch { return new Border(); }
                    }));
                }
            }

            return result;
        }
    }

    internal override FrameworkElement Create() => new TextBlock { TextWrapping = System.Windows.TextWrapping.Wrap };

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var target = (TextBlock)control;
        TextBlockRendering.ApplyRichTextBlock(target, this, previous as RichTextBlockElement);
        Clear(target);
    }

    internal override void Release(FrameworkElement control) => Clear((TextBlock)control);

    private static void Clear(TextBlock target)
    {
        foreach (var container in target.Inlines.OfType<InlineUIContainer>().ToArray())
            container.Child = null;
        target.Inlines.Clear();
        target.Text = string.Empty;
    }

    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children)
    {
        var target = (TextBlock)control;
        if (Paragraphs is null)
        {
            target.Text = Text;
            return;
        }

        Clear(target);
        var nextChild = 0;
        for (var paragraphIndex = 0; paragraphIndex < Paragraphs.Length; paragraphIndex++)
        {
            if (paragraphIndex > 0)
                target.Inlines.Add(new LineBreak());

            var paragraph = Paragraphs[paragraphIndex];
            // TextBlock has no paragraph margin/indent primitive. A zero-height
            // inline border gives TextIndent the same visual leading offset and
            // remains part of the native inline tree for deterministic clear.
            var indent = paragraph.TextIndent ?? TextIndent;
            if (indent is > 0)
                target.Inlines.Add(new InlineUIContainer(new Border { Width = indent.Value, Height = 0 }));

            foreach (var item in paragraph.Inlines ?? [])
            {
                Inline inline;
                switch (item)
                {
                    case RichTextLineBreak:
                        inline = new LineBreak();
                        break;
                    case RichTextRun run:
                        inline = new Run(run.Text ?? string.Empty);
                        break;
                    case RichTextHyperlink link:
                        inline = Link(link);
                        break;
                    case RichTextInlineUIContainer container when container.Child is not null || container.Factory is not null:
                        inline = nextChild < children.Count
                            ? new InlineUIContainer(children[nextChild++])
                            : new InlineUIContainer();
                        break;
                    case RichTextInlineUIContainer:
                        inline = new InlineUIContainer();
                        break;
                    default:
                        throw new ArgumentException($"Unsupported inline type {item.GetType()}");
                }

                TextBlockRendering.ApplyInline(inline, item, paragraph, this);
                target.Inlines.Add(inline);
            }
        }
    }

    private static Hyperlink Link(RichTextHyperlink link)
    {
        var result = new Hyperlink(new Run(link.Text ?? string.Empty));
        if (link.OnClick is { } click)
        {
            result.Click += (_, _) => click();
        }
        else if (link.NavigateUri is { } uri)
        {
            result.NavigateUri = uri;
        }

        if (link.IsTabStop is { } isTabStop)
            KeyboardNavigation.SetIsTabStop(result, isTabStop);
        if (link.TabIndex is { } tabIndex)
            KeyboardNavigation.SetTabIndex(result, tabIndex);
        return result;
    }
}

/// <summary>Small WPF compatibility enum for WinUI's hyperlink underline mode.</summary>
public enum UnderlineStyle
{
    None,
    Single,
    Double,
}

internal static class TextBlockRendering
{
    internal static void ApplyTextBlock(TextBlock target, TextBlockElement element, TextBlockElement? previous)
    {
        if (Reconciler.EnableBitmaskDiff && previous is not null)
        {
            var changed = (element.Text != previous.Text ? 1 : 0)
                | (element.FontSize != previous.FontSize ? 2 : 0)
                | (element.Weight != previous.Weight ? 4 : 0);
            if ((changed & 1) != 0) target.Text = element.Text;
            if ((changed & 2) != 0)
                ApplyNullable(target, TextBlock.FontSizeProperty, element.FontSize, previous.FontSize);
            if ((changed & 4) != 0) target.FontWeight = element.Weight ?? FontWeights.Normal;
        }
        else
        {
            if (!StringComparer.Ordinal.Equals(target.Text, element.Text))
                target.Text = element.Text;
            ApplyNullable(target, TextBlock.FontSizeProperty, element.FontSize, previous?.FontSize);
            var weight = element.Weight ?? FontWeights.Normal;
            if (target.FontWeight != weight)
                target.FontWeight = weight;
        }
        ApplyBrush(target, TextBlock.ForegroundProperty, element.Foreground, previous?.Foreground);
        ApplyNullable(target, TextBlock.FontFamilyProperty, element.FontFamily, previous?.FontFamily);
        ApplyNullable(target, TextBlock.FontStyleProperty, element.FontStyle, previous?.FontStyle);
        ApplyNullable(target, FrameworkElement.HorizontalAlignmentProperty, element.HorizontalAlignment, previous?.HorizontalAlignment);
        ApplyNullable(target, TextBlock.TextWrappingProperty, element.TextWrapping, previous?.TextWrapping);
        ApplyNullable(target, TextBlock.TextAlignmentProperty, element.TextAlignment, previous?.TextAlignment);
        ApplyNullable(target, TextBlock.TextTrimmingProperty, element.TextTrimming, previous?.TextTrimming);
        ApplyNullable(target, TextBlock.LineHeightProperty, element.LineHeight, previous?.LineHeight);
        ApplyNullable(target, TextBlock.TextDecorationsProperty, element.TextDecorations.Native, previous?.TextDecorations.Native);
        ApplyNullableAttached(target, WpfModifierProperties.IsTextSelectionEnabledProperty,
            element.IsTextSelectionEnabled, previous?.IsTextSelectionEnabled);
    }

    internal static void ApplyRichTextBlock(TextBlock target, RichTextBlockElement element, RichTextBlockElement? previous)
    {
        ApplyBrush(target, TextBlock.ForegroundProperty, element.Foreground, previous?.Foreground);
        ApplyNullable(target, TextBlock.FontFamilyProperty, element.FontFamily, previous?.FontFamily);
        ApplyNullable(target, TextBlock.FontWeightProperty, element.FontWeight, previous?.FontWeight);
        ApplyNullable(target, TextBlock.FontStyleProperty, element.FontStyle, previous?.FontStyle);
        ApplyNullable(target, TextBlock.FontStretchProperty, element.FontStretch, previous?.FontStretch);
        ApplyNullable(target, TextBlock.FontSizeProperty, element.FontSize, previous?.FontSize);
        if (element.TextWrapping is { } wrapping)
            target.TextWrapping = wrapping;
        else if (previous?.TextWrapping is not null)
            target.ClearValue(TextBlock.TextWrappingProperty);
        ApplyNullable(target, TextBlock.TextAlignmentProperty,
            element.HorizontalTextAlignment ?? element.TextAlignment,
            previous?.HorizontalTextAlignment ?? previous?.TextAlignment);
        ApplyNullable(target, TextBlock.TextTrimmingProperty, element.TextTrimming, previous?.TextTrimming);
        ApplyNullable(target, TextBlock.LineHeightProperty, element.LineHeight, previous?.LineHeight);
        ApplyNullable(target, TextBlock.LineStackingStrategyProperty, element.LineStackingStrategy, previous?.LineStackingStrategy);
        ApplyNullable(target, TextBlock.TextDecorationsProperty, element.TextDecorations?.Native, previous?.TextDecorations?.Native);
        ApplyNullableAttached(target, WpfModifierProperties.IsTextSelectionEnabledProperty,
            element.IsTextSelectionEnabled, previous?.IsTextSelectionEnabled);
        ApplyNullableAttached(target, WpfModifierProperties.IsColorFontEnabledProperty,
            element.IsColorFontEnabled, previous?.IsColorFontEnabled);
        ApplyNullableAttached(target, WpfModifierProperties.IsTextScaleFactorEnabledProperty,
            element.IsTextScaleFactorEnabled, previous?.IsTextScaleFactorEnabled);
        ApplyNullableAttached(target, WpfModifierProperties.OpticalMarginAlignmentProperty,
            element.OpticalMarginAlignment, previous?.OpticalMarginAlignment);
        ApplyNullableAttached(target, WpfModifierProperties.TextLineBoundsProperty,
            element.TextLineBounds, previous?.TextLineBounds);
        ApplyNullableAttached(target, WpfModifierProperties.TextReadingOrderProperty,
            element.TextReadingOrder, previous?.TextReadingOrder);
        ApplyNullableAttached(target, WpfModifierProperties.SelectionHighlightColorProperty,
            element.SelectionBrush, previous?.SelectionBrush);
    }

    internal static void ApplyInline(Inline target, RichTextInline inline,
        RichTextParagraph paragraph, RichTextBlockElement block)
    {
        var foreground = inline.Foreground ?? paragraph.Foreground ?? block.Foreground;
        if (foreground is not null)
            target.Foreground = foreground;
        var family = (inline.FontFamily ?? paragraph.FontFamily) is { } name ? new FontFamily(name) : block.FontFamily;
        if (family is not null)
            target.FontFamily = family;
        var size = inline.FontSize ?? paragraph.FontSize ?? block.FontSize;
        if (size is { } fontSize)
            target.FontSize = fontSize;
        var weight = inline.FontWeight ?? paragraph.FontWeight ?? block.FontWeight;
        var style = inline.FontStyle ?? paragraph.FontStyle ?? block.FontStyle;
        var stretch = inline.FontStretch ?? paragraph.FontStretch ?? block.FontStretch;
        if (inline is RichTextRun run)
        {
            if (weight is null && run.IsBold) weight = FontWeights.Bold;
            if (style is null && run.IsItalic) style = FontStyles.Italic;
        }
        if (weight is { } fontWeight) target.FontWeight = fontWeight;
        if (style is { } fontStyle) target.FontStyle = fontStyle;
        if (stretch is { } fontStretch) target.FontStretch = fontStretch;
        if (inline is RichTextRun { FlowDirection: { } direction })
            target.FlowDirection = direction;

        var decorations = (inline.TextDecorations ?? paragraph.TextDecorations ?? block.TextDecorations)?.Native;
        if (inline is RichTextRun richRun && richRun.IsStrikethrough)
            decorations = AddDecoration(decorations, TextDecorations.Strikethrough[0]);
        if (decorations is not null)
            target.TextDecorations = decorations;

        var language = inline.Language ?? paragraph.Language;
        if (!string.IsNullOrWhiteSpace(language))
            target.Language = XmlLanguage.GetLanguage(language);

        bool? scale = inline.IsTextScaleFactorEnabled ?? paragraph.IsTextScaleFactorEnabled ?? block.IsTextScaleFactorEnabled;
        if (scale is { } enabled)
            target.SetValue(WpfModifierProperties.IsTextScaleFactorEnabledProperty, enabled);
        int? spacing = inline.CharacterSpacing ?? paragraph.CharacterSpacing ??
            (block.CharacterSpacing == 0 ? null : block.CharacterSpacing);
        if (spacing is { } value && value != 0)
            target.SetValue(WpfModifierProperties.CharacterSpacingProperty, value);

        if (target is Hyperlink link && inline is RichTextHyperlink hyperlink && hyperlink.UnderlineStyle is { } underline)
        {
            link.TextDecorations = underline switch
            {
                UnderlineStyle.None => null,
                UnderlineStyle.Double => new TextDecorationCollection { TextDecorations.Underline[0] },
                _ => TextDecorations.Underline,
            };
        }
    }

    private static TextDecorationCollection AddDecoration(TextDecorationCollection? source, TextDecoration decoration)
    {
        var result = source is null ? new TextDecorationCollection() : new TextDecorationCollection(source);
        if (!result.Contains(decoration)) result.Add(decoration);
        return result;
    }

    private static void ApplyBrush(DependencyObject target, DependencyProperty property, Brush? value, Brush? previous)
    {
        if (value is not null)
            target.SetValue(property, value);
        else if (previous is not null)
            target.ClearValue(property);
    }

    private static void ApplyNullable<T>(DependencyObject target, DependencyProperty property, T? value, T? previous)
        where T : struct
    {
        if (value.HasValue)
            target.SetValue(property, value.Value);
        else if (previous.HasValue)
            target.ClearValue(property);
    }

    private static void ApplyNullable(DependencyObject target, DependencyProperty property,
        FontFamily? value, FontFamily? previous)
    {
        if (value is not null) target.SetValue(property, value);
        else if (previous is not null) target.ClearValue(property);
    }

    private static void ApplyNullable(DependencyObject target, DependencyProperty property,
        TextDecorationCollection? value, TextDecorationCollection? previous)
    {
        if (value is not null) target.SetValue(property, value);
        else if (previous is not null) target.ClearValue(property);
    }

    private static void ApplyNullableAttached<T>(DependencyObject target, DependencyProperty property,
        T? value, T? previous) where T : struct
    {
        if (value.HasValue) target.SetValue(property, value.Value);
        else if (previous.HasValue) target.ClearValue(property);
    }

    private static void ApplyNullableAttached(DependencyObject target, DependencyProperty property,
        Brush? value, Brush? previous)
    {
        if (value is not null) target.SetValue(property, value);
        else if (previous is not null) target.ClearValue(property);
    }
}

public static partial class Factories
{
    public static RichTextRun Run(string text) => new(text);
    public static RichTextHyperlink Hyperlink(string text, Action onClick) =>
        new(text, null) { OnClick = onClick ?? throw new ArgumentNullException(nameof(onClick)) };
    public static RichTextHyperlink Hyperlink(string text, Uri navigateUri) => new(text, navigateUri);
    public static RichTextInlineUIContainer InlineUI(Element child) => new() { Child = child };
    public static RichTextInlineUIContainer InlineUI(Func<FrameworkElement> factory) => new() { Factory = factory };
    public static RichTextParagraph Paragraph(params RichTextInline[] inlines) => new(inlines);
    public static RichTextBlockElement RichTextBlock(string text) => new(text);
    public static RichTextBlockElement RichTextBlock(params RichTextParagraph[] paragraphs) => new("") { Paragraphs = paragraphs };
}

public static partial class ElementExtensions
{
    public static RichTextBlockElement Set(this RichTextBlockElement el, Action<TextBlock> configure) =>
        el.ConfigureNative(c => configure((TextBlock)c));
    public static RichTextBlockElement FontFamily(this RichTextBlockElement el, string family) =>
        el with { FontFamily = new FontFamily(family) };
    public static RichTextBlockElement FontFamily(this RichTextBlockElement el, FontFamily family) =>
        el with { FontFamily = family };
    public static RichTextBlockElement Foreground(this RichTextBlockElement el, string color) =>
        el with { Foreground = ParseBrush(color) };
    public static RichTextBlockElement Foreground(this RichTextBlockElement el, Brush brush) =>
        el with { Foreground = brush };
    public static RichTextBlockElement FontStretch(this RichTextBlockElement el, FontStretch stretch) =>
        el with { FontStretch = stretch };
    public static RichTextBlockElement FontStyle(this RichTextBlockElement el, FontStyle style) =>
        el with { FontStyle = style };
    public static RichTextBlockElement FontWeight(this RichTextBlockElement el, FontWeight weight) =>
        el with { FontWeight = weight };
    public static RichTextBlockElement FontSize(this RichTextBlockElement el, double size) =>
        el with { FontSize = size };
    public static RichTextBlockElement TextAlignment(this RichTextBlockElement el, TextAlignment alignment) =>
        el with { TextAlignment = alignment };
    public static RichTextBlockElement HorizontalTextAlignment(this RichTextBlockElement el, TextAlignment alignment) =>
        el with { HorizontalTextAlignment = alignment };
    public static RichTextBlockElement TextWrapping(this RichTextBlockElement el, TextWrapping wrapping = System.Windows.TextWrapping.Wrap) =>
        el with { TextWrapping = wrapping };
    public static RichTextBlockElement TextTrimming(this RichTextBlockElement el, TextTrimming trimming) =>
        el with { TextTrimming = trimming };
    public static RichTextBlockElement LineHeight(this RichTextBlockElement el, double height) =>
        el with { LineHeight = height };
    public static RichTextBlockElement LineStackingStrategy(this RichTextBlockElement el, LineStackingStrategy strategy) =>
        el with { LineStackingStrategy = strategy };
    public static RichTextBlockElement TextDecorations(this RichTextBlockElement el, TextDecorationCollection decorations) =>
        el with { TextDecorations = decorations };
    public static RichTextBlockElement TextDecorations(this RichTextBlockElement el, Typography.TextDecorations decorations) =>
        el with { TextDecorations = decorations };
    public static RichTextParagraph TextDecorations(this RichTextParagraph paragraph, Typography.TextDecorations decorations) =>
        paragraph with { TextDecorations = decorations };
    public static RichTextRun TextDecorations(this RichTextRun run, Typography.TextDecorations decorations) =>
        run with { TextDecorations = decorations };
    public static RichTextHyperlink TextDecorations(this RichTextHyperlink link, Typography.TextDecorations decorations) =>
        link with { TextDecorations = decorations };
    public static RichTextBlockElement TextIndent(this RichTextBlockElement el, double indent) =>
        el with { TextIndent = indent };
    public static RichTextBlockElement IsTextSelectionEnabled(this RichTextBlockElement el, bool enabled = true) =>
        (el with { IsTextSelectionEnabled = enabled }).Local(WpfModifierProperties.IsTextSelectionEnabledProperty, enabled);
    public static RichTextBlockElement IsTextScaleFactorEnabled(this RichTextBlockElement el, bool enabled = true) =>
        (el with { IsTextScaleFactorEnabled = enabled }).Local(WpfModifierProperties.IsTextScaleFactorEnabledProperty, enabled);
    public static RichTextBlockElement IsColorFontEnabled(this RichTextBlockElement el, bool enabled = true) =>
        (el with { IsColorFontEnabled = enabled }).Local(WpfModifierProperties.IsColorFontEnabledProperty, enabled);
    public static RichTextBlockElement MaxLines(this RichTextBlockElement el, int maxLines) =>
        (el with { MaxLines = maxLines }).Local(WpfModifierProperties.MaxLinesProperty, maxLines);
    public static RichTextBlockElement CharacterSpacing(this RichTextBlockElement el, int spacing) =>
        (el with { CharacterSpacing = spacing }).Local(WpfModifierProperties.CharacterSpacingProperty, spacing);
    public static RichTextBlockElement SelectionHighlightColor(this RichTextBlockElement el, Brush brush) =>
        el with { SelectionBrush = brush };
    public static RichTextBlockElement SelectionHighlightColor(this RichTextBlockElement el, SolidColorBrush brush) =>
        el with { SelectionHighlightColor = brush };
    public static RichTextBlockElement OpticalMarginAlignment(this RichTextBlockElement el, OpticalMarginAlignment alignment) =>
        (el with { OpticalMarginAlignment = alignment }).Local(WpfModifierProperties.OpticalMarginAlignmentProperty, alignment);
    public static RichTextBlockElement TextLineBounds(this RichTextBlockElement el, TextLineBounds bounds) =>
        (el with { TextLineBounds = bounds }).Local(WpfModifierProperties.TextLineBoundsProperty, bounds);
    public static RichTextBlockElement TextReadingOrder(this RichTextBlockElement el, TextReadingOrder order) =>
        (el with { TextReadingOrder = order }).Local(WpfModifierProperties.TextReadingOrderProperty, order);

    public static RichTextParagraph Margin(this RichTextParagraph paragraph, double uniform) =>
        paragraph with { Margin = new Thickness(uniform) };
    public static RichTextParagraph Margin(this RichTextParagraph paragraph, double horizontal, double vertical) =>
        paragraph with { Margin = new Thickness(horizontal, vertical, horizontal, vertical) };
    public static RichTextParagraph Margin(this RichTextParagraph paragraph,
        double left = 0, double top = 0, double right = 0, double bottom = 0) =>
        paragraph with { Margin = new Thickness(left, top, right, bottom) };
    public static RichTextParagraph TextIndent(this RichTextParagraph paragraph, double indent) =>
        paragraph with { TextIndent = indent };
    public static RichTextParagraph TextAlignment(this RichTextParagraph paragraph, TextAlignment alignment) =>
        paragraph with { TextAlignment = alignment };
    public static RichTextParagraph HorizontalTextAlignment(this RichTextParagraph paragraph, TextAlignment alignment) =>
        paragraph with { HorizontalTextAlignment = alignment };
    public static RichTextParagraph LineHeight(this RichTextParagraph paragraph, double height) =>
        paragraph with { LineHeight = height };
    public static RichTextParagraph LineStackingStrategy(this RichTextParagraph paragraph, LineStackingStrategy strategy) =>
        paragraph with { LineStackingStrategy = strategy };
    public static RichTextParagraph FontSize(this RichTextParagraph paragraph, double size) =>
        paragraph with { FontSize = size };
    public static RichTextParagraph FontFamily(this RichTextParagraph paragraph, string family) =>
        paragraph with { FontFamily = family };
    public static RichTextParagraph FontWeight(this RichTextParagraph paragraph, FontWeight weight) =>
        paragraph with { FontWeight = weight };
    public static RichTextParagraph FontStyle(this RichTextParagraph paragraph, FontStyle style) =>
        paragraph with { FontStyle = style };
    public static RichTextParagraph FontStretch(this RichTextParagraph paragraph, FontStretch stretch) =>
        paragraph with { FontStretch = stretch };
    public static RichTextParagraph Foreground(this RichTextParagraph paragraph, string color) =>
        paragraph with { Foreground = ParseBrush(color) };
    public static RichTextParagraph Foreground(this RichTextParagraph paragraph, Brush brush) =>
        paragraph with { Foreground = brush };
    public static RichTextParagraph CharacterSpacing(this RichTextParagraph paragraph, int spacing) =>
        paragraph with { CharacterSpacing = spacing };
    public static RichTextParagraph TextDecorations(this RichTextParagraph paragraph, TextDecorationCollection decorations) =>
        paragraph with { TextDecorations = decorations };
    public static RichTextParagraph IsTextScaleFactorEnabled(this RichTextParagraph paragraph, bool enabled = true) =>
        paragraph with { IsTextScaleFactorEnabled = enabled };
    public static RichTextParagraph Language(this RichTextParagraph paragraph, string language) =>
        paragraph with { Language = language };

    public static RichTextRun FontSize(this RichTextRun run, double size) => run with { FontSize = size };
    public static RichTextHyperlink FontSize(this RichTextHyperlink link, double size) => link with { FontSize = size };
    public static RichTextRun FontFamily(this RichTextRun run, string family) => run with { FontFamily = family };
    public static RichTextHyperlink FontFamily(this RichTextHyperlink link, string family) => link with { FontFamily = family };
    public static RichTextRun FontWeight(this RichTextRun run, FontWeight weight) => run with { FontWeight = weight };
    public static RichTextHyperlink FontWeight(this RichTextHyperlink link, FontWeight weight) => link with { FontWeight = weight };
    public static RichTextRun FontStyle(this RichTextRun run, FontStyle style) => run with { FontStyle = style };
    public static RichTextHyperlink FontStyle(this RichTextHyperlink link, FontStyle style) => link with { FontStyle = style };
    public static RichTextRun FontStretch(this RichTextRun run, FontStretch stretch) => run with { FontStretch = stretch };
    public static RichTextHyperlink FontStretch(this RichTextHyperlink link, FontStretch stretch) => link with { FontStretch = stretch };
    public static RichTextRun Foreground(this RichTextRun run, string color) => run with { Foreground = ParseBrush(color) };
    public static RichTextRun Foreground(this RichTextRun run, Brush brush) => run with { Foreground = brush };
    public static RichTextHyperlink Foreground(this RichTextHyperlink link, string color) => link with { Foreground = ParseBrush(color) };
    public static RichTextHyperlink Foreground(this RichTextHyperlink link, Brush brush) => link with { Foreground = brush };
    public static RichTextRun CharacterSpacing(this RichTextRun run, int spacing) => run with { CharacterSpacing = spacing };
    public static RichTextHyperlink CharacterSpacing(this RichTextHyperlink link, int spacing) => link with { CharacterSpacing = spacing };
    public static RichTextRun TextDecorations(this RichTextRun run, TextDecorationCollection decorations) => run with { TextDecorations = decorations };
    public static RichTextHyperlink TextDecorations(this RichTextHyperlink link, TextDecorationCollection decorations) => link with { TextDecorations = decorations };
    public static RichTextRun IsTextScaleFactorEnabled(this RichTextRun run, bool enabled = true) => run with { IsTextScaleFactorEnabled = enabled };
    public static RichTextHyperlink IsTextScaleFactorEnabled(this RichTextHyperlink link, bool enabled = true) => link with { IsTextScaleFactorEnabled = enabled };
    public static RichTextRun Language(this RichTextRun run, string language) => run with { Language = language };
    public static RichTextHyperlink Language(this RichTextHyperlink link, string language) => link with { Language = language };
    public static RichTextRun FlowDirection(this RichTextRun run, FlowDirection direction) => run with { FlowDirection = direction };
    public static RichTextHyperlink UnderlineStyle(this RichTextHyperlink link, UnderlineStyle style) => link with { UnderlineStyle = style };
    public static RichTextHyperlink IsTabStop(this RichTextHyperlink link, bool isTabStop = true) => link with { IsTabStop = isTabStop };
    public static RichTextHyperlink TabIndex(this RichTextHyperlink link, int tabIndex) => link with { TabIndex = tabIndex };
}
