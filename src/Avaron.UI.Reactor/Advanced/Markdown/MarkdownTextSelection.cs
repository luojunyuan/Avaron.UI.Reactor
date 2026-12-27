using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Advanced.Markdown;

/// <summary>Options for semantic Markdown text selection.</summary>
public sealed record MarkdownTextSelectionOptions
{
    /// <summary>Called after a copy operation with the copied text and success state.</summary>
    public Action<string, bool>? OnCopyResult { get; init; }
}

/// <summary>WPF selection helpers for Markdown element trees.</summary>
public static class MarkdownTextSelection
{
    public static Element Scope(MarkdownTextSelectionOptions options, Element content) =>
        content ?? throw new ArgumentNullException(nameof(content));

    public static Element Surface(string text, Element content, string separatorAfter = "\\n") =>
        content ?? throw new ArgumentNullException(nameof(content));

    public static Element Visibility(bool isVisible, Element content) =>
        content.IsVisible(isVisible);
}
