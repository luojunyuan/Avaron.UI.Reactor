using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Avaron.UI.Reactor;

/// <summary>Identifies the native control used by a typed collection.</summary>
public enum TemplatedControlKind
{
    ListView,
    GridView,
    FlipView,
}

internal static class TemplatedChildren
{
    public static Element[] Build<T>(IReadOnlyList<T> items, Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(viewBuilder);
        var result = new Element[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            var child = viewBuilder(items[index], index) ??
                throw new InvalidOperationException($"The collection view builder returned null at index {index}.");
            var key = keySelector(items[index]);
            result[index] = child.Key is null && key is not null ? child.WithKey(key) : child;
        }
        return result;
    }
}

/// <summary>Base type for typed ListView, GridView and FlipView descriptors.</summary>
public abstract record TemplatedListElementBase : WpfElement
{
    public abstract TemplatedControlKind ControlKind { get; }
    public abstract int ItemCount { get; }
    public abstract Element BuildItemView(int index);
    public abstract string GetKeyAt(int index);
    public abstract int GetSelectedIndex();
}

public abstract record TemplatedListViewElementBase : TemplatedListElementBase
{
    public sealed override TemplatedControlKind ControlKind => TemplatedControlKind.ListView;
}

public abstract record TemplatedGridViewElementBase : TemplatedListElementBase
{
    public sealed override TemplatedControlKind ControlKind => TemplatedControlKind.GridView;
}

public abstract record TemplatedFlipViewElementBase : TemplatedListElementBase
{
    public sealed override TemplatedControlKind ControlKind => TemplatedControlKind.FlipView;
}

public sealed record TemplatedListViewElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : TemplatedListViewElementBase
{
    public int SelectedIndex { get; init; } = -1;
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public Action<T>? OnItemClick { get; init; }
    public ListViewSelectionMode SelectionMode { get; init; } = ListViewSelectionMode.Single;
    public string? Header { get; init; }
    public Style? ItemContainerStyle { get; init; }
    public Action<IReadOnlyList<T>>? OnSelectionChanged { get; init; }

    public override int ItemCount => Items.Count;
    public override int GetSelectedIndex() => SelectedIndex;
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    public override IReadOnlyList<Element> Children => TemplatedChildren.Build(Items, KeySelector, ViewBuilder);

    internal override FrameworkElement Create()
    {
        var list = new ListView();
        CollectionControlEvents.Attach(list);
        return list;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var list = (ListView)control;
        CollectionSelectorPatching.SetSelectionMode(list, SelectionMode);
        list.ItemContainerStyle = ItemContainerStyle;
        CollectionSelectorPatching.Update(list, SelectedIndex, OnSelectedIndexChanged,
            OnSelectionChanged is null ? null : indices =>
            {
                var picked = indices.Where(i => (uint)i < (uint)Items.Count)
                    .Select(i => Items[i]).ToArray();
                OnSelectionChanged?.Invoke(picked);
            },
            OnItemClick is null ? null : index =>
                OnItemClick?.Invoke((uint)index < (uint)Items.Count ? Items[index] : default!),
            previous is null);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is ListView list)
        {
            CollectionSelectorPatching.ApplySelection(list, SelectedIndex);
            CollectionControlEvents.State(list).Initializing = false;
        }
    }
}

public sealed record TemplatedGridViewElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : TemplatedGridViewElementBase
{
    public int SelectedIndex { get; init; } = -1;
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public Action<T>? OnItemClick { get; init; }
    public ListViewSelectionMode SelectionMode { get; init; } = ListViewSelectionMode.Single;
    public string? Header { get; init; }
    public Style? ItemContainerStyle { get; init; }
    public Action<IReadOnlyList<T>>? OnSelectionChanged { get; init; }

    public override int ItemCount => Items.Count;
    public override int GetSelectedIndex() => SelectedIndex;
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    public override IReadOnlyList<Element> Children => TemplatedChildren.Build(Items, KeySelector, ViewBuilder);

    internal override FrameworkElement Create()
    {
        var list = new ListView
        {
            ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel))),
        };
        CollectionControlEvents.Attach(list);
        return list;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var list = (ListView)control;
        CollectionSelectorPatching.SetSelectionMode(list, SelectionMode);
        list.ItemContainerStyle = ItemContainerStyle;
        CollectionSelectorPatching.Update(list, SelectedIndex, OnSelectedIndexChanged,
            OnSelectionChanged is null ? null : indices =>
            {
                var picked = indices.Where(i => (uint)i < (uint)Items.Count)
                    .Select(i => Items[i]).ToArray();
                OnSelectionChanged?.Invoke(picked);
            },
            OnItemClick is null ? null : index =>
                OnItemClick?.Invoke((uint)index < (uint)Items.Count ? Items[index] : default!),
            previous is null);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is ListView list)
        {
            CollectionSelectorPatching.ApplySelection(list, SelectedIndex);
            CollectionControlEvents.State(list).Initializing = false;
        }
    }
}

public sealed record TemplatedFlipViewElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : TemplatedFlipViewElementBase
{
    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }

    public override int ItemCount => Items.Count;
    public override int GetSelectedIndex() => SelectedIndex.GetValueOrDefault(0);
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    public override IReadOnlyList<Element> Children => TemplatedChildren.Build(Items, KeySelector, ViewBuilder);

    internal override FrameworkElement Create()
    {
        var tabs = new TabControl();
        CollectionControlEvents.Attach(tabs);
        return tabs;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        CollectionSelectorPatching.Update((TabControl)control, SelectedIndex,
            OnSelectedIndexChanged, null, null, previous is null);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is TabControl tabs)
        {
            CollectionSelectorPatching.ApplySelection(tabs, SelectedIndex);
            CollectionControlEvents.State(tabs).Initializing = false;
        }
    }
}

/// <summary>Virtualized stack descriptor base. WPF's ItemsControl supplies the item host.</summary>
public abstract record LazyStackElementBase : WpfElement
{
    public abstract int ItemCount { get; }
    public abstract Element BuildItemView(int index);
    public abstract string GetKeyAt(int index);
    public abstract Orientation Orientation { get; }
    public virtual double Spacing { get; init; } = 8;
    public virtual double EstimatedItemSize { get; init; } = 40;

    protected abstract IReadOnlyList<Element> BuildChildren();
    public override IReadOnlyList<Element> Children => BuildChildren();

    internal override FrameworkElement Create() => CreateItemsControl(Orientation);
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is ItemsControl items)
            UpdateItemsPanel(items, Orientation, Spacing);
    }

    internal static ItemsControl CreateItemsControl(Orientation orientation)
    {
        var items = new ItemsRepeater { SelectionMode = SelectionMode.Single };
        UpdateItemsPanel(items, orientation, 0);
        return items;
    }

    internal static void UpdateItemsPanel(ItemsControl items, Orientation orientation, double spacing)
    {
        var factory = new FrameworkElementFactory(typeof(VirtualizingStackPanel));
        factory.SetValue(VirtualizingStackPanel.OrientationProperty, orientation);
        items.ItemsPanel = new ItemsPanelTemplate(factory);
        VirtualizingStackPanel.SetIsVirtualizing(items, true);
        VirtualizingStackPanel.SetVirtualizationMode(items, VirtualizationMode.Recycling);
    }
}

public sealed record LazyVStackElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : LazyStackElementBase
{
    public override Orientation Orientation => Orientation.Vertical;
    public override double Spacing { get; init; } = 8;
    public override double EstimatedItemSize { get; init; } = 40;
    public override int ItemCount => Items.Count;
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    protected override IReadOnlyList<Element> BuildChildren() =>
        TemplatedChildren.Build(Items, KeySelector, ViewBuilder);
}

public sealed record LazyHStackElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : LazyStackElementBase
{
    public override Orientation Orientation => Orientation.Horizontal;
    public override double Spacing { get; init; } = 8;
    public override double EstimatedItemSize { get; init; } = 100;
    public override int ItemCount => Items.Count;
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    protected override IReadOnlyList<Element> BuildChildren() =>
        TemplatedChildren.Build(Items, KeySelector, ViewBuilder);
}

/// <summary>Non-generic base for typed ItemsRepeater descriptors.</summary>
public abstract record ItemsRepeaterElementBase : WpfElement
{
    public abstract int ItemCount { get; }
    public abstract Element BuildItemView(int index);
    public abstract string GetKeyAt(int index);
    protected abstract IReadOnlyList<Element> BuildChildren();
    public override IReadOnlyList<Element> Children => BuildChildren();

    internal override FrameworkElement Create() => new ItemsControl();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is ItemsControl items)
            LazyStackElementBase.UpdateItemsPanel(items, Orientation.Vertical, 0);
    }
}

public sealed record ItemsRepeaterElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : ItemsRepeaterElementBase
{
    public object? Layout { get; init; }
    public override int ItemCount => Items.Count;
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    protected override IReadOnlyList<Element> BuildChildren() =>
        TemplatedChildren.Build(Items, KeySelector, ViewBuilder);
}

public enum ItemsViewLayoutKind
{
    StackLayout,
    LinedFlowLayout,
    UniformGridLayout,
}

/// <summary>Non-generic base for typed ItemsView descriptors.</summary>
public abstract record ItemsViewElementBase : WpfElement
{
    public ItemsViewLayoutKind LayoutKind { get; init; } = ItemsViewLayoutKind.StackLayout;
    public ItemsViewSelectionMode SelectionMode { get; init; } = ItemsViewSelectionMode.Single;
    public bool IsItemInvokedEnabled { get; init; }
    public abstract int ItemCount { get; }
    public abstract string GetKeyAt(int index);
    public abstract Element BuildItemViewAt(int index);
    protected abstract IReadOnlyList<Element> BuildChildren();
    public override IReadOnlyList<Element> Children => BuildChildren();

    internal override FrameworkElement Create() => new ListBox();
    internal override void Patch(FrameworkElement control, Element? previous) { }
}

public sealed record ItemsViewElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : ItemsViewElementBase
{
    public Action<T>? OnItemInvoked { get; init; }
    public Action<IReadOnlyList<T>>? OnSelectionChanged { get; init; }
    public override int ItemCount => Items.Count;
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemViewAt(int index) => ViewBuilder(Items[index], index);
    protected override IReadOnlyList<Element> BuildChildren() =>
        TemplatedChildren.Build(Items, KeySelector, ViewBuilder);

    internal override FrameworkElement Create()
    {
        var list = new ListBox();
        CollectionControlEvents.Attach(list);
        return list;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var list = (ListBox)control;
        LazyStackElementBase.UpdateItemsPanel(list,
            LayoutKind == ItemsViewLayoutKind.UniformGridLayout
                ? Orientation.Horizontal
                : Orientation.Vertical,
            0);
        CollectionSelectorPatching.SetSelectionMode(list, SelectionMode);
        CollectionSelectorPatching.Update(list, default,
            null,
            OnSelectionChanged is null ? null : indices =>
            {
                var picked = indices.Where(i => (uint)i < (uint)Items.Count)
                    .Select(i => Items[i]).ToArray();
                OnSelectionChanged?.Invoke(picked);
            },
            !IsItemInvokedEnabled || OnItemInvoked is null ? null : index =>
                OnItemInvoked?.Invoke((uint)index < (uint)Items.Count ? Items[index] : default!),
            previous is null);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is ListBox list)
            CollectionControlEvents.State(list).Initializing = false;
    }
}

/// <summary>
/// A lightweight item container for typed ItemsView templates.  WPF's
/// ContentControl supplies the same single-child slot and participates in the
/// normal reconciler child synchronization.
/// </summary>
public sealed record ItemContainerElement(Element? Child) : WpfElement
{
    public bool IsSelected { get; init; }
    public override IReadOnlyList<Element> Children => Child is null ? Array.Empty<Element>() : [Child];

    internal override FrameworkElement Create() => new ContentControl();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        // Selection is represented by the containing ItemsControl in WPF.  The
        // property is retained on the descriptor for API parity and remains
        // available to callers that style the mounted ContentControl.
    }
}
