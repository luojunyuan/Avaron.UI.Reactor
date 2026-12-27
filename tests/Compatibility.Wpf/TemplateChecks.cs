using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Compatibility;

/// <summary>WPF checks for the data-driven templated collection descriptors.</summary>
internal static class TemplateChecks
{
    private sealed record Item(string Key, string Text);
    private sealed record Node(string Key, string Text, IReadOnlyList<Node>? Children = null);

    internal static async Task RunAsync(ReactorHost host)
    {
        await CheckTemplatedList(host);
        CheckTemplatedTree(host);
        CheckItemsView(host);
        CheckFactoryRecycling();
        CheckLazyStackSurface();
        await CheckVirtualListRef(host);
    }

    private static async Task CheckTemplatedList(ReactorHost host)
    {
        var items = new[] { new Item("a", "Alpha"), new Item("b", "Beta") };
        var selected = -1;
        var clicked = "";
        var element = Factories.ListView(items, item => item.Key, (item, _) => TextBlock(item.Text)) with
        {
            SelectedIndex = 0,
            OnSelectedIndexChanged = index => selected = index,
            OnItemClick = item => clicked = item?.Key ?? "",
        };

        if (element.GetSelectionMode() != ListViewSelectionMode.Single ||
            element.GetHeader() is not null || !element.GetIsItemClickEnabled())
            throw new Exception("Templated ListView metadata hooks are incomplete.");
        element.InvokeSelectionChanged(1);
        element.InvokeItemClick(1);
        if (selected != 1 || clicked != "b")
            throw new Exception("Templated ListView typed callbacks did not dispatch.");

        host.Mount(_ => element);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not ListView list || list.Items.Count != 2 || list.SelectedIndex != 0)
            throw new Exception("Templated ListView did not realize its WPF item controls.");

        list.SelectedIndex = 1;
        if (selected != 1)
            throw new Exception("Templated ListView selection event did not reach the typed callback.");
    }

    private static void CheckTemplatedTree(ReactorHost host)
    {
        var child = new Node("child", "Child");
        var root = new Node("root", "Root", [child]);
        var invoked = "";
        var expanding = "";
        var element = Factories.TreeView(
            [root],
            item => item.Key,
            item => item.Children,
            item => TextBlock(item.Text)) with
        {
            OnItemInvoked = item => invoked = item.Key,
            OnExpanding = item => expanding = item.Key,
            IsExpanded = item => item.Key == "root",
            AllowDrop = true,
            CanDragItems = true,
            CanReorderItems = true,
        };

        if (!element.GetAllowDrop() || !element.GetCanDragItems() || !element.GetCanReorderItems())
            throw new Exception("Templated TreeView drag/drop metadata hooks are incomplete.");
        host.Mount(_ => element);
        if (host.Content is not System.Windows.Controls.TreeView tree ||
            tree.Items[0] is not TreeViewItem rootItem ||
            rootItem.Header is not TextBlock { Text: "Root" } ||
            rootItem.Items.Count != 1)
            throw new Exception("Templated TreeView did not render its item template and children.");

        rootItem.RaiseEvent(new RoutedEventArgs(TreeViewItem.SelectedEvent));
        rootItem.RaiseEvent(new RoutedEventArgs(TreeViewItem.ExpandedEvent));
        if (invoked != "root" || expanding != "root")
            throw new Exception("Templated TreeView WPF events did not dispatch typed callbacks.");
    }

    private static void CheckItemsView(ReactorHost host)
    {
        var items = new[] { new Item("one", "One"), new Item("two", "Two") };
        IReadOnlyList<Item>? selected = null;
        var element = Factories.ItemsView(items, item => item.Key,
            (item, _) => Factories.ItemContainer(TextBlock(item.Text))) with
        {
            IsItemInvokedEnabled = true,
            OnItemInvoked = item => selected = [item],
            OnSelectionChanged = values => selected = values,
        };
        host.Mount(_ => element);
        if (host.Content is not ListBox list || list.Items.Count != 2)
            throw new Exception("ItemsView did not realize ItemContainer rows.");
        list.SelectedIndex = 1;
        element.InvokeSelectionChanged([1]);
        if (selected is null || selected.Count != 1 || selected[0].Key != "two")
            throw new Exception("ItemsView selection callback did not report the typed item.");
        element.InvokeItemInvoked(0);
        if (selected is null || selected[0].Key != "one")
            throw new Exception("ItemsView item-invoked callback did not report the typed item.");
    }

    private static void CheckFactoryRecycling()
    {
        var items = new[] { new Item("a", "A"), new Item("b", "B") };
        using var reconciler = new Reconciler();
        var factory = new ElementFactory<Item>(items, (item, _) => TextBlock(item.Text), reconciler, static () => { });
        var first = factory.GetElement(new ElementFactoryGetArgs { Data = 0 });
        factory.RecycleElement(new ElementFactoryRecycleArgs { Element = first });
        var reused = factory.GetElement(new ElementFactoryGetArgs { Data = 1 });
        if (!ReferenceEquals(first, reused) || reused is not TextBlock { Text: "B" })
            throw new Exception("ElementFactory did not reconcile a recycled WPF row in place.");
        factory.UpdateInPlace(items, (item, _) => TextBlock(item.Text + "!"));
        factory.RefreshRealizedItems();
        if (reused is not TextBlock { Text: "B!" })
            throw new Exception("ElementFactory did not refresh a realized row.");
    }

    private static void CheckLazyStackSurface()
    {
        var items = new[] { new Item("a", "A"), new Item("b", "B") };
        var element = Factories.LazyVStack(items, item => item.Key, (item, _) => TextBlock(item.Text));
        if (element.GetItemsSource() is not int[] source || source.Length != items.Length)
            throw new Exception("LazyVStack did not expose its source projection.");
        using var reconciler = new Reconciler();
        var factory = element.CreateFactory(reconciler, static () => { }, reconciler.Pool);
        if (!element.TryUpdateFactory(factory))
            throw new Exception("LazyVStack did not update its typed factory in place.");
    }

    private static async Task CheckVirtualListRef(ReactorHost host)
    {
        VirtualListRef? reference = null;
        host.Mount(_ => Factories.VirtualList(3, index => TextBlock(index.ToString()), @ref: value => reference = value));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (reference?.Repeater is null)
            throw new Exception("VirtualListRef did not expose its WPF repeater handle.");
    }
}
