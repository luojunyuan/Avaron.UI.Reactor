using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace Compatibility;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var host = new ReactorHost(new InputCase());
        var window = new Window
        {
            Content = host, Width = 480, Height = 400, ShowInTaskbar = false,
            ShowActivated = false, Left = -10000, Top = -10000
        };
        int result = 1;
        window.Loaded += async (_, _) =>
        {
            try
            {
                var json = await Scenarios.RunAsync(new WpfDriver(host));
                await Preview19BehaviorChecks.RunAsync(host);
                var observations = JsonSerializer.Deserialize<Dictionary<string, string[]>>(json)
                    ?? throw new InvalidOperationException("The WPF compatibility payload could not be decoded.");
                observations["review.preview19.behavior"] = await Preview19BehaviorCases.ObserveAsync();
                json = JsonSerializer.Serialize(observations);
                await ComponentChecks.RunAsync(host);
                await HookChecks.RunAsync(host);
                await PlatformChecks.RunAsync(host);
                await HostChecks.RunAsync(host);
                await DialogChecks.RunAsync(host);
                await DesktopChecks.RunAsync(host);
                await CollectionChecks.RunAsync(host);
                await ValidationChecks.RunAsync(host);
                await ControlChecks.RunAsync(host);
                await IntlChecks.RunAsync(host);
                await DockChecks.RunAsync(host);
                await ChartChecks.RunAsync(host);
                await ModifierChecks.RunAsync(host);
                await MarkdownChecks.RunAsync(host);
                await FormattingChecks.RunAsync(host);
                await ReferenceChecks.RunAsync(host);
                await DataGridChecks.RunAsync(host);
                await CommandPickerChecks.RunAsync(host);
                await FluentChecks.RunAsync(host);
                await Preview19AdapterChecks.RunAsync(host);
                await ElementStateChecks.RunAsync(host);
                await DiagnosticChecks.RunAsync(host);
                await ProtocolChecks.RunAsync(host);
                await DragChecks.RunAsync(host);
                await TextRenderingChecks.RunAsync(host);
                await EditorChecks.RunAsync(host);
                await ServiceChecks.RunAsync(host);
                await ScrollChecks.RunAsync(host);
                await FocusValidationChecks.RunAsync(host);
                await ChartRuntimeChecks.RunAsync(host);
                await SuggestChecks.RunAsync(host);
                await EmbeddedHostChecks.RunAsync();
                await TemplateChecks.RunAsync(host);
                await LayoutContractChecks.RunAsync(host);
                await CommandRuntimeChecks.RunAsync(host);
                await MediaRuntimeChecks.RunAsync(host);
                await NavigationCacheChecks.RunAsync(host);
                await PopupContractChecks.RunAsync(host);
                await CanvasProtocolChecks.RunAsync(host);
                await FormContractChecks.RunAsync(host);
                await VerifyPresentation(host);
                File.WriteAllText(args.Single(), json);
                result = 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
            }
            finally
            {
                app.Shutdown();
            }
        };
        app.Run(window);
        return result;
    }

    private sealed class Search : Component
    {
        public override Element Render() => TextBox(placeholderText: "Type here", header: "Search");
    }

    private static async Task VerifyPresentation(ReactorHost host)
    {
        host.Mount(new Search());
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var input = (TextBox)host.Content;
        var layer = AdornerLayer.GetAdornerLayer(input) ?? throw new Exception("Missing WPF adorner layer.");
        var hint = layer.GetAdorners(input)?.SingleOrDefault(a =>
            VisualTreeHelper.GetChildrenCount(a) > 0 &&
            VisualTreeHelper.GetChild(a, 0) is TextBlock { Text: "Type here" });
        if (hint is null || !hint.IsVisible || AutomationProperties.GetName(input) != "Search")
            throw new Exception("An empty input must show the placeholder and expose its accessible name.");
        input.Text = "written";
        if (hint.IsVisible) throw new Exception("Placeholder covers entered text.");
        input.Clear();
        if (!hint.IsVisible) throw new Exception("The cleared input must show its placeholder again.");
        host.Dispose();
        if (layer.GetAdorners(input)?.Contains(hint) == true)
            throw new Exception("The placeholder survived unmount.");
    }
}

internal sealed class WpfDriver(ReactorHost host) : IDriver
{
    public object Input(int index) => Find<TextBox>(host).ElementAt(index);
    public string Read(int index) => ((TextBox)Input(index)).Text;
    public void Write(int index, string text) => ((TextBox)Input(index)).Text = text;
    public void Click(int index) =>
        Find<Button>(host).ElementAt(index).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    public async Task SettleAsync() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

    private static IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
    {
        if (node is T control)
        {
            yield return control;
            yield break;
        }
        if (node is TextBox)
            yield break;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); ++i)
            foreach (var match in Find<T>(VisualTreeHelper.GetChild(node, i)))
                yield return match;
    }
}
