using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace Compatibility;

/// <summary>Focused preview.19 text and rich-text checks against real WPF controls.</summary>
internal static class TextRenderingChecks
{
    public static async Task RunAsync(ReactorHost host)
    {
        var underlined = TextBlock("before")
            .FontFamily(new FontFamily("Consolas"))
            .FontStyle(FontStyles.Italic)
            .TextDecorations(TextDecorations.Underline)
            .TextWrapping(TextWrapping.Wrap)
            .TextTrimming(TextTrimming.CharacterEllipsis)
            .LineHeight(26)
            .CharacterSpacing(120)
            .MaxLines(2)
            .IsTextSelectionEnabled();
        var root = new TextRenderRoot(underlined);
        host.Mount(root);
        await host.WaitForIdleAsync();
        var text = Require<TextBlock>(host.Content, "TextBlock did not mount.");
        if (text.Text != "before" || text.FontFamily.Source != "Consolas" || text.FontStyle != FontStyles.Italic ||
            text.TextWrapping != TextWrapping.Wrap || text.TextTrimming != TextTrimming.CharacterEllipsis ||
            Math.Abs(text.LineHeight - 26) > .001 || text.TextDecorations is null || text.TextDecorations.Count == 0)
            throw new Exception("TextBlock descriptor properties were not applied to WPF.");
        if ((int)text.GetValue(WpfModifierProperties.CharacterSpacingProperty) != 120 ||
            (int)text.GetValue(WpfModifierProperties.MaxLinesProperty) != 2 ||
            !(bool)text.GetValue(WpfModifierProperties.IsTextSelectionEnabledProperty))
            throw new Exception("TextBlock compatibility metadata was not retained.");

        root.Set(underlined with { Text = "after", TextDecorations = null, TextTrimming = null });
        await host.WaitForIdleAsync();
        text = Require<TextBlock>(host.Content, "TextBlock redraw did not preserve the native control.");
        if (text.Text != "after" || text.TextDecorations is { Count: > 0 } || text.TextTrimming != TextTrimming.None)
            throw new Exception($"TextBlock redraw did not update or clear native text properties: text={text.Text}, decorations={text.TextDecorations?.Count.ToString() ?? "null"}, trimming={text.TextTrimming}.");

        var inlineMounts = 0;
        var inlineUnmounts = 0;
        var inlineChild = TextBlock("inline")
            .OnMount(_ => inlineMounts++)
            .OnUnmount(_ => inlineUnmounts++);
        var rich = RichTextBlock(
            Paragraph(
                Run("bold") with
                {
                    IsBold = true,
                    TextDecorations = TextDecorations.Underline,
                    FlowDirection = FlowDirection.RightToLeft,
                },
                Hyperlink("link", new Uri("https://example.test")),
                new RichTextLineBreak(),
                InlineUI(inlineChild)
            ).TextIndent(8).Margin(2),
            Paragraph(Run("second")).TextAlignment(TextAlignment.Center))
            .FontSize(16)
            .Foreground(Brushes.DarkBlue)
            .TextDecorations(TextDecorations.Strikethrough)
            .SelectionHighlightColor(Brushes.Gold)
            .IsTextSelectionEnabled();

        root.Set(rich);
        await host.WaitForIdleAsync();
        var richVisual = Require<TextBlock>(host.Content, "RichTextBlock did not mount as a TextBlock.");
        if (richVisual.Inlines.Count < 5 || richVisual.Text.Length != 0)
            throw new Exception("RichTextBlock paragraphs were not rendered into WPF inlines.");
        var run = richVisual.Inlines.OfType<Run>().FirstOrDefault(r => r.Text == "bold");
        if (run is null || run.FontWeight != FontWeights.Bold || run.FlowDirection != FlowDirection.RightToLeft ||
            run.TextDecorations is null || run.TextDecorations.Count == 0)
            throw new Exception($"RichTextRun formatting was not applied to its WPF Run: run={run?.Text ?? "null"}, weight={run?.FontWeight}, flow={run?.FlowDirection}, decorations={run?.TextDecorations?.Count.ToString() ?? "null"}.");
        var link = richVisual.Inlines.OfType<Hyperlink>().SingleOrDefault();
        if (link?.NavigateUri?.ToString() != "https://example.test/")
            throw new Exception("RichTextHyperlink did not retain its NavigateUri.");
        var childContainer = richVisual.Inlines.OfType<InlineUIContainer>().SingleOrDefault(c => c.Child is TextBlock);
        if (childContainer?.Child is not TextBlock mountedInline || mountedInline.Text != "inline")
            throw new Exception("InlineUI did not reconcile a real WPF child control.");
        if ((Brush)richVisual.GetValue(WpfModifierProperties.SelectionHighlightColorProperty) != Brushes.Gold)
            throw new Exception("SelectionHighlightColor was not retained on the rich text visual.");

        var richRedraw = rich with
        {
            Paragraphs =
            [
                Paragraph(
                    Run("changed") with { IsItalic = true },
                    Hyperlink("link", new Uri("https://example.test")),
                    new RichTextLineBreak(),
                    InlineUI(TextBlock("updated inline"))).TextIndent(8),
                Paragraph(Run("second")).TextAlignment(TextAlignment.Center),
            ],
            TextDecorations = null,
        };
        root.Set(richRedraw);
        await host.WaitForIdleAsync();
        richVisual = Require<TextBlock>(host.Content, "RichTextBlock redraw did not preserve its WPF visual.");
        var redrawnChild = richVisual.Inlines.OfType<InlineUIContainer>().SingleOrDefault(c => c.Child is TextBlock)?.Child;
        if (!ReferenceEquals(redrawnChild, mountedInline) ||
            richVisual.Inlines.OfType<Run>().FirstOrDefault()?.Text != "changed")
            throw new Exception($"RichTextBlock redraw did not preserve inline child identity or update runs: same={ReferenceEquals(redrawnChild, mountedInline)}, old={mountedInline.Text}, new={(redrawnChild as TextBlock)?.Text}, runs={string.Join(",", richVisual.Inlines.OfType<Run>().Select(r => r.Text))}, mounts={inlineMounts}, unmounts={inlineUnmounts}.");

        root.Set(RichTextBlock("plain"));
        await host.WaitForIdleAsync();
        richVisual = Require<TextBlock>(host.Content, "RichTextBlock plain redraw failed.");
        if (richVisual.Text != "plain" || richVisual.Inlines.OfType<InlineUIContainer>().Any())
            throw new Exception($"RichTextBlock did not clear paragraph inlines when switching to plain text: text={richVisual.Text}, inlines={richVisual.Inlines.Count}.");

        root.Set(TextBlock("text checks done"));
        await host.WaitForIdleAsync();
    }

    private sealed class TextRenderRoot(Element initial) : Component
    {
        private Action<Element>? _set;
        private Element _initial = initial;

        public void Set(Element next) => (_set ?? throw new InvalidOperationException("Text root is not mounted."))(next);

        public override Element Render()
        {
            var state = UseState(_initial);
            _set = state.Item2;
            _initial = state.Item1;
            return state.Item1;
        }
    }

    private static T Require<T>(object? value, string message) where T : FrameworkElement =>
        value as T ?? throw new Exception(message);
}
