using Avaron.UI.Reactor.Accessibility;
using Avaron.UI.Reactor.Diagnostics;
using Avaron.UI.Reactor.Hosting;
using Microsoft.Extensions.Logging;

namespace Compatibility;

internal static class EmbeddedHostChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class TestLogger : ILogger
    {
        public readonly List<Exception> Errors = [];
        public bool IsEnabled(LogLevel level) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (level == LogLevel.Error && exception is not null) Errors.Add(exception);
        }
    }

    internal static async Task RunAsync()
    {
        var first = new Border();
        var second = new Border();
        var outer = new StackPanel { Children = { first, second } };
        var window = new Window { Content = outer, ShowActivated = false, ShowInTaskbar = false, Left = -10000, Top = -10000 };
        var previous = ReactorApp.AppLogger;
        try
        {
            window.Show();
            var logger = new TestLogger();
            ReactorApp.AppLogger = logger;
            using var embedded = new ReactorHost(window: window, logger: null) { ContentTarget = first };
            ReactorApp.AppLogger = previous;
            Action? increment = null;
            embedded.Mount(ctx =>
            {
                var (value, setValue) = ctx.UseState(0);
                increment = () => setValue(value + 1);
                return TextBlock($"value {value}");
            });
            var root = first.Child;
            Require(window.Content == outer && root is TextBlock { Text: "value 0" },
                "Embedding replaced the window layout or failed to publish into a target.");
            embedded.ContentTarget = second;
            increment!();
            await embedded.WaitForIdleAsync();
            Require(first.Child is null && second.Child == root && root is TextBlock { Text: "value 1" },
                "Retargeting lost the mounted control or did not detach the previous target.");
            var failure = new InvalidOperationException("test host logging");
            embedded.RenderErrorHandler = _ => TextBlock("recovered");
            embedded.Mount(_ => throw failure);
            Require(second.Child is TextBlock { Text: "recovered" } && logger.Errors.SequenceEqual([failure]),
                "Error fallback or construction-time logger was lost.");
            using var replacement = new ReactorHost(window) { ContentTarget = second };
            replacement.Mount(_ => TextBlock("other host"));
            embedded.Dispose();
            Require(second.Child is TextBlock { Text: "other host" },
                "Disposal erased another host's content.");
            replacement.Dispose();
            Require(second.Child is null && window.Content == outer, "Owned content survived host disposal.");
        }
        finally
        {
            ReactorApp.AppLogger = previous;
            window.Close();
        }

        var panel = new SemanticPanel { RangeMinimum = 10, RangeMaximum = 90, IsReadOnly = false };
        var peer = new SemanticPanelAutomationPeer(panel);
        peer.SetValue(14);
        panel.IsReadOnly = true;
        peer.SetValue(20);
        Require(peer.IsReadOnly && peer.Minimum == 10 && peer.Maximum == 90 && peer.SmallChange == 1 &&
            peer.LargeChange == 8 && peer.Value == 14 && panel.RangeValue == 14,
            "Public range automation must track panel state and honor read-only.");
        var source = new SourceLocation(FilePath: "test.cs", LineNumber: 5, ColumnNumber: 7);
        Require(source.Line == 5 && source.Column == 7 && new Ref<int>(initial: 4).Current == 4,
            "Named reference and source-location arguments failed.");
    }
}
