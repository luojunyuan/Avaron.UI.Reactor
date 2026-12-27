using System.Windows.Controls;
using System.Windows.Threading;

namespace Compatibility;

internal static class ComponentChecks
{
    private static readonly Context<string> Tag = new("default");
    private static int unmounts;

    private sealed class Root : Component
    {
        public int Renders { get; private set; }
        public override Element Render()
        {
            Renders++;
            return Component<Bridge>();
        }
    }

    private sealed class Bridge : Component
    {
        public override Element Render() => Component<Leaf, int>(42);
    }

    private sealed class Leaf : Component<int>
    {
        public override Element Render()
        {
            var (switched, change) = UseState(false);
            var text = $"{Props}-{UseContext(Tag)}";
            UseEffect(() => () => unmounts++, Array.Empty<object>());
            return switched ? TextBlock(text) : Button(text, () => change(true));
        }
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var root = new Root();
        host.ProvideContext(Tag, "first");
        host.Mount(root);
        if (host.Content is not Button { Content: "42-first" } button)
            throw new Exception("Nested component lost value props or inherited context.");
        button.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (root.Renders != 1 || host.Content is not TextBlock { Text: "42-first" })
            throw new Exception("An isolated child update failed to replace the host's root visual.");
        host.ProvideContext(Tag, "second");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not TextBlock { Text: "42-second" })
            throw new Exception("Updated context did not reach a descendant.");
        host.RemoveContext(Tag);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not TextBlock { Text: "42-default" })
            throw new Exception("Removed context did not restore its default.");
        host.Mount(new HeadingCase());
        if (unmounts != 1)
            throw new Exception($"Expected one nested cleanup, found {unmounts}.");
        var panel = (StackPanel)host.Content;
        if (System.Windows.Automation.AutomationProperties.GetHeadingLevel(panel.Children[0]) != System.Windows.Automation.AutomationHeadingLevel.Level1 ||
            System.Windows.Automation.AutomationProperties.GetHeadingLevel(panel.Children[1]) != System.Windows.Automation.AutomationHeadingLevel.Level2)
            throw new Exception("Heading levels must be visible to UI Automation.");
    }

    private sealed class HeadingCase : Component
    {
        public override Element Render() => VStack(Heading("First"), SubHeading("Second"));
    }
}
