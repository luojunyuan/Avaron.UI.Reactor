using System.Windows.Controls;
using System.Windows.Media;
using Avaron.UI.Reactor.Hosting;
using Avaron.UI.Reactor.Navigation;

namespace Compatibility;

internal static class HostChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static async Task RunAsync(ReactorHost host)
    {
        var scoped = new Context<string>("default");
        var seen = new List<string>();
        var refText = TypedElementRef.Create<TextBlock>();
        int mounts = 0, unmounts = 0;
        Action<int> advance = null!;
        host.Mount(ctx =>
        {
            var (step, next) = ctx.UseState(0);
            advance = next;
            return Grid([GridSize.Star(2).MinSize(20).MaxSize(200)], [GridSize.Px(32)],
                RenderEachTime(inner =>
                {
                    var label = TextBlock(inner.UseContext(scoped)).Ref(refText)
                        .OnMount(_ => mounts++).OnUnmount(_ => unmounts++);
                    return step == 0 ? label.Opacity(0.4).Foreground("#008080") : label;
                }).Provide(scoped, step == 0 ? "here" : "there"),
                Memo(inner => { seen.Add(inner.UseContext(scoped)); return Empty(); }, 1));
        });
        var grid = (Grid)host.Content;
        Check(grid.ColumnDefinitions[0] is { MinWidth: 20, MaxWidth: 200 } &&
            grid.RowDefinitions[0].Height.Value == 32, "Typed grid tracks lost constraints.");
        var first = refText.Current;
        Check(first is { Text: "here", Opacity: 0.4 } && seen.SequenceEqual(["default"]), "Scoped context leaked.");
        advance(1);
        await host.WaitForIdleAsync();
        Check(ReferenceEquals(first, refText.Current) && first is { Text: "there", Opacity: 1 } &&
            mounts == 1 && seen.Count == 1, "Memo, context, identity or modifier reset failed.");

        int constructions = 0, patches = 0;
        host.Mount(ctx =>
        {
            var (step, next) = ctx.UseState(0);
            advance = next;
            return XamlHost(() => { constructions++; return new TextBox { Text = "native" }; },
                control => { control.Tag = step; patches++; }, step == 2 ? "two" : "one");
        });
        Check(refText.Current is null && unmounts == 1, "Stale element reference or missing unmount.");
        var native = (TextBox)host.Content;
        native.Text = "retained";
        advance(1);
        await host.WaitForIdleAsync();
        Check(ReferenceEquals(native, host.Content) && native.Text == "retained" && patches == 2 && constructions == 1,
            "XamlHost rebuilt stable content.");
        advance(2);
        await host.WaitForIdleAsync();
        Check(!ReferenceEquals(native, host.Content) && constructions == 2, "XamlHost ignored a new type key.");

        host.Mount(_ => ErrorBoundary(RenderEachTime(_ => throw new InvalidOperationException("sample")),
            ex => TextBlock(ex.Message)));
        Check(host.Content is Border { Child: TextBlock { Text: "sample" } }, "Error boundary did not recover.");

        NavigationHandle<string> nav = null!;
        host.Mount(ctx =>
        {
            nav = ctx.UseNavigation("home");
            return NavigationHost(nav, route => RenderEachTime(page =>
                TextBlock($"{route}:{page.UseNavigation<string>().CurrentRoute}")));
        });
        Check(nav.Navigate("settings"), "Route was not pushed.");
        await host.WaitForIdleAsync();
        Check(host.Content is Border { Child: TextBlock { Text: "settings:settings" } }, "Child route context missing.");
        var snapshot = nav.GetState();
        Check(nav.GoBack() && nav.CurrentRoute == "home" && nav.CanGoForward, "Back stack broken.");
        Check(nav.GoForward() && nav.Replace("about") && nav.CurrentRoute == "about", "Forward or replace failed.");
        nav.SetState(snapshot);
        await host.WaitForIdleAsync();
        Check(nav.CurrentRoute == "settings", "Navigation state did not restore.");

        var sizes = new List<(double W, double H)>();
        host.Mount(ctx =>
        {
            var (width, setWidth) = ctx.UseState(128);
            advance = setWidth;
            return Border(FitParent((w, h) =>
            {
                sizes.Add((w, h));
                return TextBlock("sized");
            }, new FitParentOptions { Debounce = TimeSpan.Zero })).Size(width, 72);
        });
        await host.WaitForIdleAsync();
        Check(sizes.Count > 0 && sizes[^1] == (128, 72), "FitParent failed to commit initial size.");
        advance(184);
        await host.WaitForIdleAsync();
        Check(sizes[^1] == (184, 72), "FitParent failed to commit a resize.");

        host.Mount(_ => HStack(Rectangle().Fill(Brushes.Green).Size(12, 8),
            Path2D().Data("M0,0 L8,8").Stroke(Brushes.Red), Icon(Symbol.Add)));
        var shapes = (StackPanel)host.Content;
        Check(shapes.Children[0] is System.Windows.Shapes.Rectangle { Width: 12 } &&
            shapes.Children[1] is System.Windows.Shapes.Path { Data: not null } &&
            shapes.Children[2] is Viewbox { Child: TextBlock { Text.Length: 1 } }, "Missing WPF shape or glyph.");

        await VerifyWindow();
        await VerifyVirtualization(host);
        await VerifyCommands(host);
    }

    private static async Task VerifyVirtualization(ReactorHost host)
    {
        VirtualListRef? list = null;
        int builds = 0, start = -1, end = -1;
        host.Mount(_ => VirtualList(100_000, index =>
        {
            builds++;
            return TextBlock($"Row {index}");
        }, itemHeight: 24, @ref: value => list = value,
            onVisibleRangeChanged: (a, b) => (start, end) = (a, b)).Size(248, 120));
        await host.WaitForIdleAsync();
        Check(list != null && builds is > 0 and < 100 && start == 0 && end is >= 3 and <= 5,
            $"VirtualList did not constrain initial realization ({builds}, {start}, {end}).");
        list!.ScrollToIndex(75000);
        await host.WaitForIdleAsync();
        Check(start == 75000 && end < 75006 && builds < 200,
            $"VirtualList scrolled to unexpected range {start}..{end} ({builds} builds).");
        host.Mount(_ => RichTextBlock(Paragraph(Run("Before"), InlineUI(TextBlock("inline")), Run("After"))));
        Check(host.Content is TextBlock { Inlines.Count: 3 } && list.ScrollOffset == 0,
            "VirtualList retained its scroll viewer or inline content was lost.");
    }

    private static async Task VerifyCommands(ReactorHost host)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int invoked = 0;
        host.Mount(ctx => Button(ctx.UseCommand(new Command
        {
            Label = "Run",
            ExecuteAsync = () => { invoked++; return gate.Task; }
        })));
        var button = (Button)host.Content;
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        await host.WaitForIdleAsync();
        Check(invoked == 1 && !button.IsEnabled, "Reentrant command was not guarded.");
        gate.SetResult();
        await host.WaitForIdleAsync();
        Check(button.IsEnabled && invoked == 1, "Async completion did not re-enable command.");
        host.Mount(_ => CommandBar([AppBarButton("File"), AppBarSeparator(), AppBarToggleButton("Pin")]));
        Check(host.Content is ToolBar { Items.Count: 3 }, "Command bar did not mount its actions.");
        int opened = 0, closed = 0;
        host.Mount(_ => Flyout(Button("Launch"), ContentFlyout(TextBlock("Details")))
            .Opened(() => opened++).Closed(() => closed++));
        var target = (Button)((Border)host.Content).Child;
        target.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        await host.WaitForIdleAsync();
        Check(opened == 1, "Flyout did not open.");
        host.Mount(_ => TextBlock("closed"));
        Check(closed <= 1, "Duplicate flyout close notifications.");
    }

    private static async Task VerifyWindow()
    {
        var spec = new WindowSpec
        {
            Key = WindowKey.Of("check"), Title = "WPF host test", Width = 320, Height = 200,
            StartPosition = WindowStartPosition.Manual, ManualPosition = (-10000, -10000),
            ShowInTaskbar = false, ActivateOnOpen = false
        };
        var commits = 0;
        var cleanups = 0;
        using var window = ReactorApp.OpenWindow(spec, ctx =>
        {
            var size = ctx.UseWindowSize();
            ctx.UseEffect(() => () => cleanups++);
            return TextBlock(ctx.UseWindow().Spec.Title + ":" + size.Width);
        }, h => h.OnRenderComplete = (_, _, _) => commits++);
        await window.Host.WaitForIdleAsync();
        Check(ReactorApp.FindWindow(spec.Key.Value) == window && window.Dpi > 0, "Window not registered.");
        window.SetSize(400, 260);
        await window.Host.WaitForIdleAsync();
        Check(window.Host.Content is TextBlock label && label.Text.StartsWith("WPF host test:400") &&
            commits >= 2, "Size changes must refresh the window hook.");
        window.Close();
        Check(cleanups == 1 && ReactorApp.FindWindow(spec.Key.Value) is null, "Closing window leaked its root.");
    }
}
