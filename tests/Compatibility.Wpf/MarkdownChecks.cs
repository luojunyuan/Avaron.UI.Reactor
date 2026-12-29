using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using System.Reflection;
using Avaron.UI.Reactor.Advanced.Markdown;

namespace Compatibility;

internal static class MarkdownChecks
{
    public static async Task RunAsync(ReactorHost host)
    {
        var markdown = "# Heading\n\nA **bold** and *italic* [link](https://example.com).\n\n- one\n- two\n\n```csharp\nvar x = 1;\n```";
        var root = Markdown(markdown);
        if (root is not StackElement document || document.Children.Length < 4)
            throw new Exception($"Markdown did not produce the expected block element tree ({root.GetType().Name}).");
        if (document.Children[0] is not RichTextBlockElement heading || heading.Paragraphs is not { Length: 1 })
            throw new Exception("Markdown heading did not produce rich text.");
        var headingRun = heading.Paragraphs[0].Inlines.OfType<RichTextRun>().SingleOrDefault();
        if (headingRun?.Text != "Heading" || headingRun.FontWeight != FontWeights.Bold)
            throw new Exception("Markdown heading formatting was not preserved.");

        var optionsCalls = 0;
        var customized = Markdown("## Custom", new MarkdownOptions
        {
            Heading = (level, element) =>
            {
                if (level != 2) throw new Exception("Markdown heading callback received the wrong level.");
                optionsCalls++;
                return element;
            }
        });
        if (optionsCalls != 1 || customized is not StackElement)
            throw new Exception("Markdown heading callback was not invoked.");

        var table = Markdown("| A | B |\n| :- | -: |\n| 1 | 2 |", new MarkdownOptions { ParserFlags = MarkdownParserFlags.DialectGitHub });
        if (table is not StackElement tableDocument || tableDocument.Children.OfType<GridElement>().SingleOrDefault() is not { } grid || grid.Children.Length != 4)
            throw new Exception("Markdown table did not produce a populated WPF grid.");
        if (grid.Children[0].GridColumn != 0 || grid.Children[1].GridColumn != 1)
            throw new Exception("Markdown table cell coordinates were not preserved.");

        var alerts = Markdown("> [!WARNING]\n> Be careful.");
        if (alerts is not StackElement alertDocument || alertDocument.Children.Length != 1 || alertDocument.Children[0] is not BorderElement)
            throw new Exception("Markdown admonition did not produce the default WPF chrome.");

        var threw = false;
        try
        {
            Markdown("0123456789", new MarkdownOptions { MaxInputBytes = 4 });
        }
        catch (ArgumentException)
        {
            threw = true;
        }
        if (!threw) throw new Exception("Markdown MaxInputBytes was not enforced.");

        host.Mount(_ => root);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not FrameworkElement visual || Find<TextBlock>(visual) is null)
            throw new Exception("Markdown did not render to WPF text visuals.");
        if (Find<Hyperlink>(visual) is null)
            throw new Exception("Markdown links did not render as WPF hyperlinks.");

        (string Text, bool Success)? copyResult = null;
        var selectionOptions = new MarkdownTextSelectionOptions
        {
            OnCopyResult = (text, success) => copyResult = (text, success),
        };
        var selectedTree = Markdown("# Selectable\n\nbody", new MarkdownOptions
        {
            TextSelection = selectionOptions,
        });
        var scopedTree = MarkdownTextSelection.Scope(selectionOptions, selectedTree);
        host.Mount(_ => scopedTree);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var selectionHost = FindByTypeName(host.Content as DependencyObject, "MarkdownSelectionHost");
        var selectionMarkers = FindAllByTypeName(host.Content as DependencyObject, "MarkdownSelectionMarker");
        if (selectionHost is null || selectionMarkers.Count < 2)
            throw new Exception("Markdown text selection did not mount a scope and semantic surfaces.");
        var selectAll = selectionHost.GetType().GetMethod("SelectAll", BindingFlags.Instance | BindingFlags.NonPublic);
        var copySelection = selectionHost.GetType().GetMethod("CopySelection", BindingFlags.Instance | BindingFlags.NonPublic);
        selectAll?.Invoke(selectionHost, null);
        string? copied = null;
        copySelection?.Invoke(selectionHost, [(Action<string>)(text => copied = text)]);
        if (copied != "Selectable\nbody" || copyResult is not ("Selectable\nbody", true))
            throw new Exception($"Markdown selection did not aggregate semantic surface text ({copyResult?.Text ?? "<none>"}).");
        copySelection!.Invoke(selectionHost, [(Action<string>)(_ => throw new InvalidOperationException("Unavailable"))]);
        if (copyResult is not ("Selectable\nbody", false))
            throw new Exception("Markdown selection did not report a failed copy.");

        var scope = (FrameworkElement)selectionHost;
        var first = (FrameworkElement)selectionMarkers[0];
        var last = (FrameworkElement)selectionMarkers[^1];
        var point = last.TranslatePoint(new Point(1, last.ActualHeight / 2), scope);
        var position = selectionHost.GetType().GetMethod("PositionAt", BindingFlags.Instance | BindingFlags.NonPublic);
        if (position?.Invoke(selectionHost, [point, first]) is not int offset || offset != "Selectable\n".Length)
            throw new Exception("Pointer capture did not follow selection to the next Markdown block.");

        host.Mount(_ => MarkdownTextSelection.Scope(selectionOptions,
            MarkdownTextSelection.Surface("A👩‍💻", TextBlock("A👩‍💻"))));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var unicode = FindByTypeName(host.Content as DependencyObject, "MarkdownSelectionHost")!;
        selectAll!.Invoke(unicode, null);
        var move = unicode.GetType().GetMethod("MoveCaret", BindingFlags.Instance | BindingFlags.NonPublic);
        move!.Invoke(unicode, [-1]);
        copySelection.Invoke(unicode, [(Action<string>)(text => copied = text)]);
        if (copied != "A")
            throw new Exception("A Markdown selection split a multicodepoint grapheme.");
    }

    private static T? Find<T>(DependencyObject node) where T : DependencyObject
    {
        if (node is T match) return match;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (Find<T>(VisualTreeHelper.GetChild(node, i)) is { } found) return found;
        if (node is TextBlock text)
            foreach (var inline in text.Inlines.OfType<Inline>())
                if (inline is T inlineMatch) return inlineMatch;
        return null;
    }

    private static DependencyObject? FindByTypeName(DependencyObject? node, string name)
    {
        if (node is null) return null;
        if (node.GetType().Name == name) return node;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (FindByTypeName(VisualTreeHelper.GetChild(node, i), name) is { } found) return found;
        return null;
    }

    private static List<DependencyObject> FindAllByTypeName(DependencyObject? node, string name)
    {
        var result = new List<DependencyObject>();
        if (node is null) return result;
        if (node.GetType().Name == name) result.Add(node);
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            result.AddRange(FindAllByTypeName(VisualTreeHelper.GetChild(node, i), name));
        return result;
    }
}
