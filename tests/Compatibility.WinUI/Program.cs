using System.IO;
using System.Text.Json;

namespace Compatibility;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
        {
            Console.Error.WriteLine("Usage: Compatibility.WinUI <absolute-output-json-path>");
            return 2;
        }

        string output = Path.GetFullPath(args[0]);
        bool started = false;

        try
        {
            ReactorApp.Run<InputCase>(
                title: "Compatibility.WinUI",
                width: 480,
                height: 320,
                configure: host =>
                {
                    // The first render has installed the real WinUI tree by the time this
                    // callback runs. Defer one low-priority turn so layout and any queued
                    // Reactor render pass have completed before the driver walks the tree.
                    host.OnRenderComplete = (_, _, _) =>
                    {
                        if (started)
                            return;

                        started = true;
                        try
                        {
                            var dispatcher = ReactorApp.UIDispatcher
                                ?? throw new InvalidOperationException("Reactor UI dispatcher is unavailable.");
                            if (!dispatcher.TryEnqueue(DispatcherQueuePriority.Low,
                                    () => _ = RunScenariosAsync(host, output)))
                                throw new InvalidOperationException("Could not schedule compatibility scenarios.");
                        }
                        catch (Exception exception)
                        {
                            Console.Error.WriteLine(exception);
                            try { ReactorApp.Exit(1); }
                            catch { Environment.Exit(1); }
                        }
                    };
                });
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static async Task RunScenariosAsync(ReactorHost host, string output)
    {
        try
        {
            string json = await Scenarios.RunAsync(new WinUiDriver(host));
            await Preview19BehaviorChecks.RunAsync(host);
            var observations = JsonSerializer.Deserialize<Dictionary<string, string[]>>(json)
                ?? throw new InvalidOperationException("The WinUI compatibility payload could not be decoded.");
            observations["review.preview19.behavior"] = await Preview19BehaviorCases.ObserveAsync();
            json = JsonSerializer.Serialize(observations);
            File.WriteAllText(output, json);
            ReactorApp.Exit();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            // ReactorApp.Exit(nonzero) tears down WinUI and terminates the process with the
            // requested status. This avoids leaving Application.Start's dispatcher running
            // when an assertion or output write fails.
            try { ReactorApp.Exit(1); }
            catch { Environment.Exit(1); }
        }
    }
}

internal sealed class WinUiDriver(ReactorHost host) : IDriver
{
    public object Input(int index) => Find<TextBox>(Root).ElementAt(index);

    public string Read(int index) => ((TextBox)Input(index)).Text;

    public void Write(int index, string text) => ((TextBox)Input(index)).Text = text;

    public void Click(int index)
    {
        var button = Find<Button>(Root).ElementAt(index);
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button)
            ?? new ButtonAutomationPeer(button);
        if (peer.GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke)
            throw new InvalidOperationException("WinUI Button does not expose IInvokeProvider.");
        invoke.Invoke();
    }

    public async Task SettleAsync()
    {
        await host.WaitForIdleAsync();

        var dispatcher = ReactorApp.UIDispatcher
            ?? throw new InvalidOperationException("Reactor UI dispatcher is unavailable.");
        var completion = new TaskCompletionSource<object?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        if (!dispatcher.TryEnqueue(DispatcherQueuePriority.Low,
                () => completion.TrySetResult(null)))
            throw new InvalidOperationException("Could not yield to the WinUI dispatcher.");
        await completion.Task;

        // A write or click can request a render while the first idle check is running. The
        // second check observes that pass before the scenario reads controls again.
        await host.WaitForIdleAsync();
    }

    private DependencyObject Root => host.Window.Content as DependencyObject
        ?? throw new InvalidOperationException("Reactor root content is not mounted.");

    private static IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
    {
        if (node is T control)
        {
            yield return control;
            yield break;
        }

        // A WinUI TextBox template contains implementation Buttons (for example the
        // clear-text affordance). Those are not part of Compatibility's visual input
        // contract. Treat each TextBox as a leaf while looking for the scenario's
        // sibling Button, just as a user sees the TextBox as one control.
        if (node is TextBox)
            yield break;

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); ++i)
        {
            foreach (var match in Find<T>(VisualTreeHelper.GetChild(node, i)))
                yield return match;
        }
    }
}
