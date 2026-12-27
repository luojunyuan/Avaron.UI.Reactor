using System.Collections;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;

namespace Avaron.UI.Reactor.Core.V1Protocol;

public abstract record ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    internal virtual void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control) { }
    internal virtual void Release(UnmountContext ctx, TElement element, TControl control) { }
}

public sealed record None<TElement, TControl> : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement;

public sealed record SingleContent<TElement, TControl>(
    Func<TElement, Element?> GetChild,
    Action<TControl, UIElement?> SetChild) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    private readonly ConditionalWeakTable<TControl, Slot> _slots = new();
    public Func<TControl, UIElement?>? GetCurrentChild { get; init; }

    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var slot = _slots.GetOrCreateValue(control);
        var current = ctx.ReconcileChild(slot.Child ?? GetCurrentChild?.Invoke(control), GetChild(element), replacement =>
        {
            SetChild(control, replacement);
            slot.Child = replacement;
        });
        if (!ReferenceEquals(current, slot.Child) || oldEl is null)
            SetChild(control, current);
        slot.Child = current;
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control)
    {
        if (_slots.Remove(control))
            SetChild(control, null);
    }

    private sealed class Slot
    {
        public UIElement? Child { get; set; }
    }
}

public sealed record NamedSlot<TElement, TControl>(
    string Name, Func<TElement, Element?> GetChild, Action<TControl, UIElement?> SetChild)
    where TElement : Element where TControl : FrameworkElement
{
    public Func<TControl, UIElement?>? GetCurrentChild { get; init; }
}

public sealed record NamedSlots<TElement, TControl>(IReadOnlyList<NamedSlot<TElement, TControl>> Slots)
    : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    private readonly ConditionalWeakTable<TControl, Dictionary<string, UIElement?>> _mounted = new();

    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var current = _mounted.GetOrCreateValue(control);
        foreach (var slot in Slots)
        {
            var previous = current.TryGetValue(slot.Name, out var child) ? child : slot.GetCurrentChild?.Invoke(control);
            var next = ctx.ReconcileChild(previous, slot.GetChild(element), replacement =>
            {
                slot.SetChild(control, replacement);
                current[slot.Name] = replacement;
            });
            if (!ReferenceEquals(previous, next) || oldEl is null)
                slot.SetChild(control, next);
            current[slot.Name] = next;
        }
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control)
    {
        if (_mounted.Remove(control))
        {
            foreach (var slot in Slots)
                slot.SetChild(control, null);
        }
    }
}

public sealed record Panel<TElement, TControl>(
    Func<TElement, IReadOnlyList<Element>> GetChildren,
    Func<TControl, UIElementCollection> GetCollection) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    public Action<TControl, UIElement, Element>? PerChildAttached { get; init; }
    public bool PerChildAttachedReadsAttachedOnly { get; init; }
    public Action<TControl, IReadOnlyList<(UIElement Mounted, Element ChildElement)>>? PerChildAttachedAfterAll { get; init; }

    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var children = GetChildren(element);
        var collection = GetCollection(control);
        Present(ctx.ReconcileChildren(this, children, Present));

        void Present(IReadOnlyList<UIElement> visuals)
        {
            ChildrenStrategyCollection.Sync(collection, visuals.Select(static child => (object)child).ToArray());
            for (var index = 0; index < visuals.Count; index++)
                PerChildAttached?.Invoke(control, visuals[index], children[index]);
            if (PerChildAttachedAfterAll is { } afterAll)
                afterAll(control, visuals.Zip(children, static (mounted, child) => (mounted, child)).ToArray());
        }
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control) => GetCollection(control).Clear();
}

public sealed record ItemsHost<TElement, TControl>(
    Func<TElement, IReadOnlyList<object>> GetItems,
    Func<TControl, IList<object>> GetCollection) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    private readonly ConditionalWeakTable<TControl, CollectionHandle> _collections = new();
    public Func<object?, object?, bool>? ItemEquals { get; init; }
    public Action<TControl, IList<object>>? SetCollection { get; init; }

    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        IList<object> items = SetCollection is { } setCollection
            ? _collections.GetValue(control, target =>
            {
                var collection = new System.Collections.ObjectModel.ObservableCollection<object>();
                setCollection(target, collection);
                return new CollectionHandle(collection);
            }).Items
            : GetCollection(control);
        ChildrenStrategyCollection.Sync(items, GetItems(element), ItemEquals ?? Equals);
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control)
    {
        if (_collections.TryGetValue(control, out var handle))
        {
            handle.Items.Clear();
            _collections.Remove(control);
        }
        else
            GetCollection(control).Clear();
    }

    private sealed class CollectionHandle(IList<object> items)
    {
        public IList<object> Items { get; } = items;
    }
}

public sealed record TemplatedItems<TItem, TElement, TControl>(
    Func<TElement, IReadOnlyList<TItem>> GetItems,
    Func<TItem, int, string> KeySelector,
    Func<TItem, int, Element> BuildItemView) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control)
    {
        var children = GetItems(element).Select((item, index) =>
            BuildItemView(item, index) with { Key = KeySelector(item, index) }).ToArray();
        var items = ((ItemsControl)(FrameworkElement)control).Items;
        Present(ctx.ReconcileChildren(this, children, Present));

        void Present(IReadOnlyList<UIElement> visuals) =>
            ChildrenStrategyCollection.Sync(items, visuals.Cast<object>().ToArray());
    }

    internal override void Release(UnmountContext ctx, TElement element, TControl control) =>
        ((ItemsControl)(FrameworkElement)control).Items.Clear();
}

public sealed record Imperative<TElement, TControl>(
    Action<MountContext, TElement, TElement, TControl> Reconcile) : ChildrenStrategy<TElement, TControl>
    where TElement : Element where TControl : FrameworkElement
{
    public Action<UnmountContext, TControl>? Unmount { get; init; }

    internal override void Apply(MountContext ctx, TElement? oldEl, TElement element, TControl control) =>
        Reconcile(ctx, oldEl!, element, control);

    internal override void Release(UnmountContext ctx, TElement element, TControl control) =>
        Unmount?.Invoke(ctx, control);
}

internal static class ChildrenStrategyCollection
{
    internal static void Sync(IList collection, IReadOnlyList<object> items) =>
        Sync(items, () => collection.Count, index => collection[index], collection.Insert, collection.RemoveAt, ReferenceEquals);

    internal static void Sync(IList<object> collection, IReadOnlyList<object> items, Func<object?, object?, bool> equals) =>
        Sync(items, () => collection.Count, index => collection[index], collection.Insert, collection.RemoveAt, equals);

    private static void Sync(IReadOnlyList<object> items, Func<int> count, Func<int, object?> get,
        Action<int, object> insert, Action<int> remove, Func<object?, object?, bool> equals)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (index < count() && equals(get(index), item))
                continue;

            for (var source = index + 1; source < count(); source++)
            {
                if (equals(get(source), item))
                {
                    item = get(source)!;
                    remove(source);
                    break;
                }
            }

            insert(index, item);
        }

        while (count() > items.Count)
            remove(count() - 1);
    }
}
