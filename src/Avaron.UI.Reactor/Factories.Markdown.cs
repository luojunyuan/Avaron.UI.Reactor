using Avaron.UI.Reactor.Advanced.Markdown;

namespace Avaron.UI.Reactor;

/// <summary>Markdown factory methods for the WPF Reactor element DSL.</summary>
public static partial class Factories
{
    /// <summary>Render a Markdown string as a WPF Reactor element tree.</summary>
    public static Element Markdown(string markdown) => MarkdownBuilder.Build(markdown, null);

    /// <summary>Render Markdown using parser and rendering options.</summary>
    public static Element Markdown(string markdown, MarkdownOptions options) =>
        MarkdownBuilder.Build(markdown, options);
}
