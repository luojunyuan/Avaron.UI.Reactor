using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        var active = first;
        var splitCompleted = false;
        var ratios = new Dictionary<string, double[]>();
        var manager = new DockManager
        {
            Layout = new DockSplit(
                Orientation.Horizontal,
                [
                    new DockTabGroup([first, second], SelectedIndex: 0),
                    new DockTabGroup(
                        [new Document
                        {
                            Key = "third",
                            Title = "Third",
                            Content = TextBlock("third")
                        }])
                ]),
            ActiveDocument = first,
            SplitRatios = ratios,
            OnActiveContentChanged = args => active = args.ActiveContent as Document ?? active,
            OnSplitterDragCompleted = () => splitCompleted = true,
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
        if (!loaded.Success
            || loaded.Root is not DockSplit loadedSplit
            || loadedSplit.Children.Count != 2
            || loadedSplit.Children[0] is not DockTabGroup group
            || group.Documents.Count != 2)
            throw new Exception("Dock layout did not round-trip through JSON.");

        var tab = Find<TabControl>(content)!;
        tab.SelectedIndex = 1;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (!Equals(active.Key, "second"))
            throw new Exception("Dock tab selection did not update the active document callback.");

        var splitter = Find<GridSplitter>(content);
        if (splitter is null)
            throw new Exception("Dock split did not render an adjustable GridSplitter.");
        splitter.RaiseEvent(new DragCompletedEventArgs(0, 0, false));
        if (!splitCompleted)
            throw new Exception("Dock splitter did not report a completed drag.");

        var close = Find<Button>(tab.SelectedItem as DependencyObject);
        if (close is null)
            throw new Exception("Dock tab did not render a close button.");
        close.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var afterClose = Find<TabControl>(host.Content as DependencyObject);
        if (afterClose is null || afterClose.Items.Count != 1)
            throw new Exception("Dock tab close did not remove the document from the live layout.");

        var model = new DockHostModel();
        model.Dock(first, DockTarget.Center);
        if (model.AllContent().Any())
            throw new Exception("A newly-created host unexpectedly contained panes before its queued operation was drained.");

        var old = host.Content as DependencyObject;
        host.Mount(_ => TextBlock("released"));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (old is Panel panel && panel.Children.Count != 0)
            throw new Exception("Dock release left native visual children attached.");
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
