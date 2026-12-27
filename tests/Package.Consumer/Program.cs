using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Localization;
using static Avaron.UI.Reactor.Factories;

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
            window.Close();
        }
        if (Counter.Disposed != 1) throw new InvalidOperationException("Expected one effect cleanup.");
        app.Shutdown();
        Console.WriteLine("Package consumer passed WPF, state, callbacks, cleanup, .resw and custom factory checks.");
    }
}
