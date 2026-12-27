using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using Avaron.UI.Reactor.Docking;
using Avaron.UI.Reactor.Docking.Persistence;

namespace Compatibility;

internal static class DockChecks
{
    public static async Task RunAsync(ReactorHost host)
    {
        var first = new Document { Key = "first", Title = "First", Content = TextBlock("first") };
        var second = new Document { Key = "second", Title = "Second", Content = TextBlock("second") };
        var manager = new DockManager
        {
            Layout = new DockTabGroup([first, second], SelectedIndex: 0),
            ActiveDocument = first
        };
        host.Mount(_ => manager);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var content = host.Content as DependencyObject;
        if (content is null || Find<TabControl>(content) is null)
        {
            var childCount = content is null ? 0 : VisualTreeHelper.GetChildrenCount(content);
            throw new Exception($"DockManager did not render a WPF TabControl ({host.Content?.GetType().FullName}, children={childCount}).");
        }

        var json = DockLayoutSerializer.Save(manager.Layout, activeKey: first.Key);
        var loaded = DockLayoutSerializer.Load(json);
        if (!loaded.Success || loaded.Root is not DockTabGroup group || group.Documents.Count != 2)
            throw new Exception("Dock layout did not round-trip through JSON.");

        var model = new DockHostModel();
        model.Dock(first, DockTarget.Center);
        if (model.AllContent().Any())
            throw new Exception("A newly-created host unexpectedly contained panes before its queued operation was drained.");
    }

    private static T? Find<T>(DependencyObject? node) where T : DependencyObject
    {
        if (node is T value) return value;
        if (node is null) return null;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (Find<T>(VisualTreeHelper.GetChild(node, i)) is { } found) return found;
        return null;
    }
}
