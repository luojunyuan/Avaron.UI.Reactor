using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Core;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

internal static class CommandRuntimeChecks
{
    private sealed class SingleElement(Element element) : Component
    {
        public override Element Render() => element;
    }

    public static async Task RunAsync(ReactorHost host)
    {
        await VerifyCommandBindings();
        await VerifyCommandBarAndMetadata(host);
        await VerifySplitButtons(host);
        await VerifyCommandBarFlyout(host);
    }

    private static async Task VerifyCommandBindings()
    {
        var explicitCalls = 0;
        Action explicitCallback = () => explicitCalls++;
        var command = new Command { Label = "Run", Execute = () => throw new Exception("fallback ran") };
        Check(ReferenceEquals(CommandBindings.EffectiveCallback(explicitCallback, command), explicitCallback),
            "An explicit command callback must take precedence.");
        ((Action)CommandBindings.EffectiveCallback(null, new Command { Label = "Run", Execute = explicitCallback })!).Invoke();
        Check(explicitCalls == 1, "EffectiveCallback did not expose the command action.");
        Check(CommandBindings.EffectiveCallback(null, new Command { Label = "Metadata" }) is null &&
            CommandBindings.EffectiveCallback(null, null) is null,
            "Metadata-only or null commands must not produce a callback.");

        var invoked = 0;
        CommandBindings.Invoke(new Command { Label = "Sync", Execute = () => invoked++ });
        Check(invoked == 1, "Invoke did not run a synchronous command.");

        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CommandBindings.Invoke(new Command
        {
            Label = "Async",
            ExecuteAsync = async () =>
            {
                await Task.Yield();
                completed.SetResult();
            },
        });
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(2));
    }

    private static async Task VerifyCommandBarAndMetadata(ReactorHost host)
    {
        var calls = 0;
        var accelerator = Accelerator(Key.R, ModifierKeys.Control);
        var command = new Command
        {
            Label = "Run",
            Execute = () => calls++,
            AccessKey = "R",
            Description = "Run the command",
            Accelerator = accelerator,
            Icon = SymbolIcon("Accept"),
        };
        var fromFactory = AppBarButton(command);
        var fromModifier = AppBarButton("old").Command(command);
        Check(fromFactory.Label == command.Label && fromFactory.IsEnabled &&
            fromFactory.AccessKey == command.AccessKey && fromFactory.Description == command.Description &&
            fromFactory.IconElement == command.Icon && fromFactory.KeyboardAccelerators is [var first] &&
            first == accelerator, "AppBarButton(Command) dropped command metadata.");
        Check(fromModifier.Label == command.Label && fromModifier.OnClick is not null &&
            fromModifier.AccessKey == command.AccessKey && fromModifier.Description == command.Description &&
            fromModifier.IconElement == command.Icon && fromModifier.KeyboardAccelerators is [var second] &&
            second == accelerator, "AppBarButton.Command did not preserve command metadata.");

        var bar = await Mount<ToolBar>(host,
            CommandBar([fromFactory, AppBarSeparator(), AppBarToggleButton("Pin")]));
        Check(bar.Items.Count == 3, "CommandBar did not mount primary commands and separators.");
        var button = bar.Items[0] as Button;
        Check(button is not null && button.ToolTip as string == command.Description &&
            AutomationProperties.GetHelpText(button) == command.Description &&
            AutomationProperties.GetAccessKey(button) == command.AccessKey,
            "AppBarButton metadata did not reach the WPF control.");
        button!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(calls == 1, "An AppBarButton command did not run on click.");
    }

    private static async Task VerifySplitButtons(ReactorHost host)
    {
        var splitCalls = 0;
        var split = await Mount<Border>(host, SplitButton("Run", () => splitCalls++));
        Find<Button>(split).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(splitCalls == 1, "SplitButton primary click did not invoke its callback.");

        var toggleCalls = 0;
        var toggle = await Mount<Border>(host,
            ToggleSplitButton("Pin", false, value => { if (value) toggleCalls++; }));
        var toggleButton = Find<ToggleButton>(toggle);
        toggleButton.IsChecked = true;
        Check(toggleCalls == 1, "ToggleSplitButton did not invoke its toggle callback.");

        var commandCalls = 0;
        var command = new Command { Label = "Command", Execute = () => commandCalls++ };
        var commandSplit = await Mount<Border>(host, SplitButton(command));
        Find<Button>(commandSplit).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(commandCalls == 1, "SplitButton(Command) did not invoke its command.");

        var commandToggle = await Mount<Border>(host, ToggleSplitButton(command));
        Find<ToggleButton>(commandToggle).IsChecked = true;
        Check(commandCalls == 2, "ToggleSplitButton(Command) did not invoke its command.");
    }

    private static async Task VerifyCommandBarFlyout(ReactorHost host)
    {
        var element = CommandBarFlyout(Button("target")) with
        {
            Placement = FlyoutPlacementMode.Bottom,
            IsOpen = false,
        };
        Check(element.PrimaryCommands is null && element.SecondaryCommands is null &&
            element.Placement == FlyoutPlacementMode.Bottom,
            "CommandBarFlyout optional command arrays or placement were not preserved.");
        _ = await Mount<Border>(host, element);
        host.Mount(new SingleElement(TextBlock("released")));
        await host.WaitForIdleAsync();
    }

    private static async Task<T> Mount<T>(ReactorHost host, Element element) where T : class
    {
        host.Mount(new SingleElement(element));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return host.Content as T ?? throw new InvalidOperationException(
            $"Expected {typeof(T).Name}, got {host.Content?.GetType().Name ?? "null"}.");
    }

    private static T Find<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T result) return result;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = Find<T>(VisualTreeHelper.GetChild(root, i));
            if (child is not null) return child;
        }
        throw new InvalidOperationException($"Could not find {typeof(T).Name} in {root.GetType().Name}.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
