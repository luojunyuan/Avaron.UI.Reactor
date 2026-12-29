using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Avaron.UI.Reactor.Core;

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
    public new bool Equals(Element? other) => Equals((object?)other);

    public abstract TemplatedControlKind ControlKind { get; }
    public abstract int ItemCount { get; }
    public abstract Element BuildItemView(int index);
    public abstract string GetKeyAt(int index);
    public abstract int GetSelectedIndex();
    public abstract ListViewSelectionMode GetSelectionMode();
    public abstract string? GetHeader();
    public abstract bool GetIsItemClickEnabled();
    public abstract void InvokeItemClick(int index);
    public abstract void InvokeSelectionChanged(int index);

    /// <summary>Applies a native WPF configuration callback attached by Set.</summary>
    public virtual void ApplyControlSetters(object control)
    {
        if (control is FrameworkElement element)
            Configure?.Invoke(element);
    }

    /// <summary>Creates the typed row factory used by a virtualizing host.</summary>
    public virtual IElementFactory CreateFactory(
        Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        throw new NotSupportedException($"{GetType().Name} does not expose a typed row factory.");

    public virtual bool TryUpdateFactory(IElementFactory existingFactory) => false;

    public virtual void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater) { }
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
    public override ListViewSelectionMode GetSelectionMode() => SelectionMode;
    public override string? GetHeader() => Header;
    public override bool GetIsItemClickEnabled() => OnItemClick is not null;
    public override void InvokeItemClick(int index) =>
        OnItemClick?.Invoke((uint)index < (uint)Items.Count ? Items[index] : default!);
    public override void InvokeSelectionChanged(int index) => OnSelectedIndexChanged?.Invoke(index);
    public override void ApplyControlSetters(object control) => base.ApplyControlSetters(control);
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    public override IReadOnlyList<Element> Children => TemplatedChildren.Build(Items, KeySelector, ViewBuilder);

    public override IElementFactory CreateFactory(Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        new ElementFactory<T>(Items, ViewBuilder, reconciler, requestRerender, pool);

    public override bool TryUpdateFactory(IElementFactory existingFactory)
    {
        if (existingFactory is ElementFactory<T> factory)
        {
            factory.UpdateInPlace(Items, ViewBuilder);
            return true;
        }
        return false;
    }

    public override void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater)
    {
        if (factory is ElementFactory<T> typed)
            typed.RefreshRealizedItems(repeater);
    }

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
    public override ListViewSelectionMode GetSelectionMode() => SelectionMode;
    public override string? GetHeader() => Header;
    public override bool GetIsItemClickEnabled() => OnItemClick is not null;
    public override void InvokeItemClick(int index) =>
        OnItemClick?.Invoke((uint)index < (uint)Items.Count ? Items[index] : default!);
    public override void InvokeSelectionChanged(int index) => OnSelectedIndexChanged?.Invoke(index);
    public override void ApplyControlSetters(object control) => base.ApplyControlSetters(control);
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    public override IReadOnlyList<Element> Children => TemplatedChildren.Build(Items, KeySelector, ViewBuilder);

    public override IElementFactory CreateFactory(Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        new ElementFactory<T>(Items, ViewBuilder, reconciler, requestRerender, pool);

    public override bool TryUpdateFactory(IElementFactory existingFactory)
    {
        if (existingFactory is ElementFactory<T> factory)
        {
            factory.UpdateInPlace(Items, ViewBuilder);
            return true;
        }
        return false;
    }

    public override void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater)
    {
        if (factory is ElementFactory<T> typed)
            typed.RefreshRealizedItems(repeater);
    }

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
    public override ListViewSelectionMode GetSelectionMode() => ListViewSelectionMode.Single;
    public override string? GetHeader() => null;
    public override bool GetIsItemClickEnabled() => false;
    public override void InvokeItemClick(int index) { }
    public override void InvokeSelectionChanged(int index) => OnSelectedIndexChanged?.Invoke(index);
    public override void ApplyControlSetters(object control) => base.ApplyControlSetters(control);
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    public override IReadOnlyList<Element> Children => TemplatedChildren.Build(Items, KeySelector, ViewBuilder);

    public override IElementFactory CreateFactory(Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        new ElementFactory<T>(Items, ViewBuilder, reconciler, requestRerender, pool);

    public override bool TryUpdateFactory(IElementFactory existingFactory)
    {
        if (existingFactory is ElementFactory<T> factory)
        {
            factory.UpdateInPlace(Items, ViewBuilder);
            return true;
        }
        return false;
    }

    public override void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater)
    {
        if (factory is ElementFactory<T> typed)
            typed.RefreshRealizedItems(repeater);
    }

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
    public new bool Equals(Element? other) => Equals((object?)other);

    public abstract int ItemCount { get; }
    public abstract Element BuildItemView(int index);
    public abstract string GetKeyAt(int index);
    public abstract Orientation Orientation { get; }
    public virtual double Spacing { get; init; } = 8;
    public virtual double EstimatedItemSize { get; init; } = 40;
    public abstract object GetItemsSource();
    public virtual IElementFactory CreateFactory(
        Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        throw new NotSupportedException($"{GetType().Name} does not expose a typed row factory.");
    public virtual bool TryUpdateFactory(IElementFactory existingFactory) => false;
    public virtual void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater) { }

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
    public override object GetItemsSource() => Enumerable.Range(0, Items.Count).ToArray();
    public override IElementFactory CreateFactory(Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        new ElementFactory<T>(Items, ViewBuilder, reconciler, requestRerender, pool);
    public override bool TryUpdateFactory(IElementFactory existingFactory)
    {
        if (existingFactory is ElementFactory<T> factory)
        {
            factory.UpdateInPlace(Items, ViewBuilder);
            return true;
        }
        return false;
    }
    public override void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater)
    {
        if (factory is ElementFactory<T> typed)
            typed.RefreshRealizedItems(repeater);
    }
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
    public override object GetItemsSource() => Enumerable.Range(0, Items.Count).ToArray();
    public override IElementFactory CreateFactory(Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        new ElementFactory<T>(Items, ViewBuilder, reconciler, requestRerender, pool);
    public override bool TryUpdateFactory(IElementFactory existingFactory)
    {
        if (existingFactory is ElementFactory<T> factory)
        {
            factory.UpdateInPlace(Items, ViewBuilder);
            return true;
        }
        return false;
    }
    public override void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater)
    {
        if (factory is ElementFactory<T> typed)
            typed.RefreshRealizedItems(repeater);
    }
    protected override IReadOnlyList<Element> BuildChildren() =>
        TemplatedChildren.Build(Items, KeySelector, ViewBuilder);
}

/// <summary>Non-generic base for typed ItemsRepeater descriptors.</summary>
public abstract record ItemsRepeaterElementBase : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public abstract int ItemCount { get; }
    public abstract Element BuildItemView(int index);
    public abstract string GetKeyAt(int index);
    public Controls.Layout? Layout { get; init; }
    public virtual IElementFactory CreateFactory(
        Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        throw new NotSupportedException($"{GetType().Name} does not expose a typed row factory.");
    public virtual bool TryUpdateFactory(IElementFactory existingFactory) => false;
    public virtual void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater) { }
    protected abstract IReadOnlyList<Element> BuildChildren();
    public override IReadOnlyList<Element> Children => BuildChildren();

    internal override FrameworkElement Create() => new ItemsRepeater();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (previous is ItemsRepeaterElementBase old && Equals(old.Layout, Layout)) return;
        var repeater = (ItemsRepeater)control;
        repeater.Layout = Layout;
        (Layout ?? Controls.Layout.Default).Apply(repeater);
    }
}

public sealed record ItemsRepeaterElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, int, Element> ViewBuilder) : ItemsRepeaterElementBase
{
    public override int ItemCount => Items.Count;
    public override string GetKeyAt(int index) => KeySelector(Items[index]);
    public override Element BuildItemView(int index) => ViewBuilder(Items[index], index);
    public override IElementFactory CreateFactory(Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        new ElementFactory<T>(Items, ViewBuilder, reconciler, requestRerender, pool);
    public override bool TryUpdateFactory(IElementFactory existingFactory)
    {
        if (existingFactory is ElementFactory<T> factory)
        {
            factory.UpdateInPlace(Items, ViewBuilder);
            return true;
        }
        return false;
    }
    public override void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater)
    {
        if (factory is ElementFactory<T> typed)
            typed.RefreshRealizedItems(repeater);
    }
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
    public new bool Equals(Element? other) => Equals((object?)other);

    public ItemsViewLayoutKind LayoutKind { get; init; } = ItemsViewLayoutKind.StackLayout;
    public ItemsViewSelectionMode SelectionMode { get; init; } = ItemsViewSelectionMode.Single;
    public bool IsItemInvokedEnabled { get; init; }
    public abstract int ItemCount { get; }
    public abstract string GetKeyAt(int index);
    public abstract Element BuildItemViewAt(int index);
    public virtual IElementFactory CreateFactory(
        Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        throw new NotSupportedException($"{GetType().Name} does not expose a typed row factory.");
    public virtual bool TryUpdateFactory(IElementFactory existingFactory) => false;
    public virtual void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater) { }
    public virtual void InvokeItemInvoked(int index) { }
    public virtual void InvokeSelectionChanged(IReadOnlyList<int> indices) { }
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
    private Element GuardedViewBuilder(T item, int index)
    {
        var built = ViewBuilder(item, index) ??
            throw new InvalidOperationException($"The collection view builder returned null at index {index}.");
        if (built is not ItemContainerElement)
            throw new InvalidOperationException(
                $"ItemsView viewBuilder at index {index} returned {built.GetType().Name}; " +
                "ItemsView requires an ItemContainer root; wrap with ItemContainer(...).");
        return built;
    }

    public override Element BuildItemViewAt(int index) => GuardedViewBuilder(Items[index], index);
    public override IElementFactory CreateFactory(Reconciler reconciler, Action requestRerender, ElementPool? pool) =>
        new ElementFactory<T>(Items, GuardedViewBuilder, reconciler, requestRerender, pool);
    public override bool TryUpdateFactory(IElementFactory existingFactory)
    {
        if (existingFactory is ElementFactory<T> factory)
        {
            factory.UpdateInPlace(Items, GuardedViewBuilder);
            return true;
        }
        return false;
    }
    public override void RefreshRealizedItems(IElementFactory factory, ItemsRepeater repeater)
    {
        if (factory is ElementFactory<T> typed)
            typed.RefreshRealizedItems(repeater);
    }
    public override void InvokeItemInvoked(int index)
    {
        if ((uint)index < (uint)Items.Count)
            OnItemInvoked?.Invoke(Items[index]);
    }
    public override void InvokeSelectionChanged(IReadOnlyList<int> indices)
    {
        if (OnSelectionChanged is null) return;
        var selected = new List<T>(indices.Count);
        foreach (var index in indices)
            if ((uint)index < (uint)Items.Count)
                selected.Add(Items[index]);
        OnSelectionChanged(selected);
    }
    protected override IReadOnlyList<Element> BuildChildren() =>
        TemplatedChildren.Build(Items, KeySelector, GuardedViewBuilder);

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
    public new bool Equals(Element? other) => Equals((object?)other);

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
