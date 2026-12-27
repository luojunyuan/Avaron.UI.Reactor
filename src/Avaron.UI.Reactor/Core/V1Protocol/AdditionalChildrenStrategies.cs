using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Reactor.Core.Internal;

namespace Avaron.UI.Reactor.Core.V1Protocol;

public sealed record TemplatedItemsErased<TElement, TControl>(
    Func<TElement, IKeyedItemSource> GetSource) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var source = GetSource(element);
        var children = Enumerable.Range(0, source.ItemCount).Select(index =>
            source.BuildItemView(index) with { Key = source.GetKeyAt(index) }).ToArray();
        var collection = ((ItemsControl)(FrameworkElement)control).Items;
        ChildrenStrategyCollection.Sync(collection, ctx.ReconcileChildren(this, children).Cast<object>().ToArray());
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control) =>
        ((ItemsControl)(FrameworkElement)control).Items.Clear();
}

public sealed record PreMountedItems<TElement, TControl>(
    Func<TElement, IItemViewSource> GetSource,
    Func<TControl, IList<object>> GetCollection) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var source = GetSource(element);
        var children = Enumerable.Range(0, source.ItemCount).Select(index => source.BuildItemView(index)).ToArray();
        ChildrenStrategyCollection.Sync(GetCollection(control),
            ctx.ReconcileChildren(this, children).Cast<object>().ToArray(), ReferenceEquals);
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control) =>
        GetCollection(control).Clear();
}

public sealed record TreeChildren<TElement, TControl>(
    Func<TElement, IReadOnlyList<TreeViewNodeData>> GetNodes) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : TreeView
{
    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var nodes = GetNodes(element).Select(static node => (Element)new TreeNodeElement(node, null, null)).ToArray();
        ChildrenStrategyCollection.Sync(control.Items, ctx.ReconcileChildren(this, nodes).Cast<object>().ToArray());
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control) =>
        control.Items.Clear();
}

public sealed record TabItemsHost<TElement, TControl, TItem>(
    Func<TElement, IReadOnlyList<TItem>> GetItems,
    Func<TControl, IList<object>> GetCollection,
    Func<TItem, Element> GetContent,
    Func<TItem, UIElement?, object> CreateContainer,
    Action<TItem, TItem, object>? UpdateContainer = null) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    private readonly ConditionalWeakTable<TControl, Dictionary<UIElement, (TItem Item, object Container)>> _containers = new();

    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var items = GetItems(element);
        var visuals = ctx.ReconcileChildren(this, items.Select(GetContent).ToArray());
        var state = _containers.GetOrCreateValue(control);
        var next = new Dictionary<UIElement, (TItem Item, object Container)>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < visuals.Count; index++)
        {
            var child = visuals[index];
            var item = items[index];
            object container;
            if (state.TryGetValue(child, out var previous))
            {
                container = previous.Container;
                UpdateContainer?.Invoke(previous.Item, item, container);
            }
            else
                container = CreateContainer(item, child);
            next.Add(child, (item, container));
        }

        ChildrenStrategyCollection.Sync(GetCollection(control), visuals.Select(child => next[child].Container).ToArray(), ReferenceEquals);
        state.Clear();
        foreach (var entry in next)
            state.Add(entry.Key, entry.Value);
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control)
    {
        GetCollection(control).Clear();
        _containers.Remove(control);
    }
}

public sealed record AttachedPropWriter<TChildElement>(
    string Name,
    Func<TChildElement, object?> Get,
    Action<UIElement, object?> Write)
    where TChildElement : Element;
