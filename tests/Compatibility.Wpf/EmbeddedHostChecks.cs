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
        CheckBasicDescriptors();
        await CheckHostControl();
        await CheckConnectedMove();
    }

    private static async Task CheckConnectedMove()
    {
        var window = new Window { Width = 320, Height = 200, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false };
        try
        {
            using var host = new ReactorHost(window);
            Action? advance = null;
            host.Mount(ctx =>
            {
                var (second, setSecond) = ctx.UseState(false);
                advance = () => setSecond(true);
                return VStack(0, TextBlock("spacer").Height(second ? 80 : 10),
                    TextBlock("moving").ConnectedAnimation("item").WithKey(second ? "b" : "a"));
            });
            window.Show();
            await host.WaitForIdleAsync();
            var panel = (Panel)host.Content;
            var first = panel.Children[1];
            advance!();
            await host.WaitForIdleAsync();
            var target = (TextBlock)panel.Children[1];
            Require(first != target, "Connected move did not replace the keyed source.");
            if (SystemParameters.ClientAreaAnimation)
            {
                Require(target.RenderTransform is System.Windows.Media.TransformGroup,
                    "Matching keys did not schedule a movement after layout.");
            }
            host.Reconciler.FlushConnectedAnimations();
            host.Dispose();
            Require(target.RenderTransform is not System.Windows.Media.TransformGroup,
                "Connected motion was not restored when the host was disposed.");
        }
        finally { window.Close(); }
    }

    private sealed class LabelComponent : Component
    {
        public int Renders;
        public override Element Render() => TextBlock($"render {++Renders}");
    }

    private static async Task CheckHostControl()
    {
        ReactorApp.RegisterAllBuiltIns();
        ReactorApp.RegisterAllBuiltIns();
        using var host = new ReactorHostControl { ComponentFactory = () => new LabelComponent() };
        host.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Require(host.RootComponent is LabelComponent, "Configured host did not mount.");
        var manual = new LabelComponent();
        host.Mount(manual);
        var label = host.Content;
        host.Mount(manual);
        await host.WaitForIdleAsync();
        host.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        Require(host.Content == label && manual.Renders == 2, "Repeated mount discarded a manual root.");
        host.Dispose();
        host.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Require(host.RootComponent is null, "A disposed host was reactivated.");
    }

    private static void CheckBasicDescriptors()
    {
        using var engine = new Reconciler();
        var text = new TextBlockElement(Content: "first");
        var styled = text with { FontSize = 31, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var first = new BorderElement(Child: styled) { CornerRadius = 4, BorderThickness = 3 };
        var native = (Border)engine.Mount(first, static () => { })!;
        var label = (TextBlock)native.Child;
        Require(label.FontSize == 31 && label.TextWrapping == TextWrapping.Wrap &&
            label.TextAlignment == TextAlignment.Center && native.CornerRadius == new CornerRadius(4) &&
            native.BorderThickness == new Thickness(3), "Text and border record properties were not applied.");
        var next = Border(text, borderThickness: new Thickness(1, 2, 3, 4), cornerRadius: new CornerRadius(4, 3, 2, 1));
        engine.Reconcile(first, next, native, static () => { });
        Require(native.Child == label && label.ReadLocalValue(System.Windows.Controls.TextBlock.FontSizeProperty) == DependencyProperty.UnsetValue &&
            label.TextWrapping == TextWrapping.NoWrap && label.TextAlignment == TextAlignment.Left &&
            native.BorderThickness == new Thickness(1, 2, 3, 4) && native.CornerRadius == new CornerRadius(4, 3, 2, 1),
            "Reconciliation must clear removed text values and retain per-edge WPF dimensions.");
        var oldDiff = Reconciler.EnableBitmaskDiff;
        try
        {
            Reconciler.EnableBitmaskDiff = true;
            var changed = text with { Content = "new", FontSize = 24, Weight = FontWeights.Bold };
            engine.Reconcile(next, next with { Child = changed }, native, static () => { });
            Require(native.Child == label && label.Text == "new" && label.FontSize == 24 && label.FontWeight == FontWeights.Bold,
                "The opt-in text update path missed descriptor changes.");
        }
        finally { Reconciler.EnableBitmaskDiff = oldDiff; }
        var (caption, click) = new ButtonElement(Label: "continue", OnClick: null);
        Require(caption == "continue" && click is null && ThreeStateCheckBox(true).CheckedState is true,
            "Button deconstruction or three-state initialization changed.");
    }
}
