using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Advanced.Markdown;
using Avaron.UI.Reactor.Advanced.Win2D;
using Avaron.UI.Reactor.Charting.D3;
using Avaron.UI.Reactor.Docking;
using Avaron.UI.Reactor.Docking.Persistence;
using Avaron.UI.Reactor.Localization;
using static Avaron.UI.Reactor.Factories;
using static Avaron.UI.Reactor.Charting.Charts;

namespace Package.Consumer;

[GenerateWpfControlFactory(typeof(Label), "CreateLabel", IncludeProperties = new[] { "Content" })]
public static partial class CustomControls { }

internal sealed class Counter : Component
{
    internal static int Disposed;
    public override Element Render()
    {
#if CHECK_ANALYZER
        if (Disposed == 0) UseState(0);
#endif
        var (count, setCount) = UseState(0);
        UseEffect(() => () => Disposed++);
        return VStack(
            CustomControls.CreateLabel(content: Loc.Greeting.Key),
            TextBlock($"Count {count}").FontSize(16).Bold(),
            TextBox(placeholderText: "Note"),
            Button(label: "Add").Width(100).Click(() => setCount(count + 1))).Margin(12);
    }
}

internal static class Program
{
    private static void CheckAdvanced(ReactorHost host)
    {
        var layout = new DockTabGroup([new Document { Key = "sample", Title = "Notes" }]);
        var saved = DockLayoutSerializer.Save(layout, activeKey: "sample");
        if (DockLayoutSerializer.Load(saved) is not { Success: true, ActiveKey: "sample" })
            throw new InvalidOperationException("The installed package did not round-trip a layout.");

        host.Mount(_ => Markdown("## Notes", new MarkdownOptions
        {
            Heading = (level, _) => TextBlock($"Heading {level}").MaxLines(1)
        }));
        host.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (host.Content is not StackPanel { Children.Count: 1 } block ||
            block.Children[0] is not TextBlock { Text: "Heading 2" })
            throw new InvalidOperationException("Markdown options did not reach the installed WPF renderer.");

        var scale = new LinearScale([0, 10], [0, 100]);
        host.Mount(_ => (Element)LineChart(new[] { 0, 1, 2 }, i => i, i => scale.Map(i)).Width(160).Height(100));
        host.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (host.Content is not Canvas { Children.Count: > 0 })
            throw new InvalidOperationException("The installed chart did not draw.");

        host.Mount(_ => Win2DCanvas((_, _) => { }).UseSharedDevice(useSharedDevice: true));
        host.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (host.Content is not CanvasControl { UseSharedDevice: true })
            throw new InvalidOperationException("Canvas named argument was not applied.");
    }

    [STAThread]
    private static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var provider = new ReswResourceProvider();
        if (provider.GetString("en-US", Loc.Greeting.Namespace, Loc.Greeting.Key) != "Hello")
            throw new InvalidOperationException("Package did not deploy the generated key's .resw file.");
        using (var host = new ReactorHost(new Counter()))
        {
            var window = new Window { Content = host, ShowInTaskbar = false, ShowActivated = false,
                Width = 320, Height = 220, Left = -10000, Top = -10000 };
            window.Show();
            var stack = (StackPanel)host.Content;
            var input = (TextBox)stack.Children[2];
            var add = (Button)stack.Children[3];
            input.Text = "保留";
            add.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            if (((Label)stack.Children[0]).Content as string != "Greeting" ||
                ((TextBlock)stack.Children[1]).Text != "Count 1" ||
                !ReferenceEquals(input, stack.Children[2]) || input.Text != "保留" || add.Width != 100)
                throw new InvalidOperationException("Package consumer UI failed.");
            CheckAdvanced(host);
            window.Close();
        }
        if (Counter.Disposed != 1) throw new InvalidOperationException("Expected one effect cleanup.");
        app.Shutdown();
        Console.WriteLine("Package consumer passed WPF, Advanced, state, callbacks, cleanup, .resw and custom factory checks.");
    }
}
