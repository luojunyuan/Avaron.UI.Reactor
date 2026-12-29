using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Selection modes shared by the WPF ListView and GridView descriptors.</summary>
public enum ListViewSelectionMode
{
    Single,
    Multiple,
    Extended,
}

/// <summary>Selection modes for the typed ItemsView descriptor.</summary>
public enum ItemsViewSelectionMode
{
    None,
    Single,
    Multiple,
}

/// <summary>Incremental loading policy retained for API parity with preview.19.</summary>
public enum IncrementalLoadingTrigger
{
    Edge,
    None,
}

/// <summary>Data used to create a Pivot tab.</summary>
public sealed record PivotItemData(string Header, Element Content);

internal sealed class CollectionControlState
{
    public bool SuppressSelection;
    public Action<int>? SelectedIndexChanged;
    public Action<IReadOnlyList<int>>? SelectionChanged;
    public Action<int>? ItemClick;
    public Optional<int> ControlledSelectedIndex;
    public bool Initializing;
}

internal static class CollectionControlEvents
{
    public static void Attach(Selector selector)
    {
        selector.SelectionChanged += OnSelectionChanged;
        selector.AddHandler(Mouse.MouseUpEvent, new MouseButtonEventHandler(OnItemClick), true);
        selector.KeyDown += OnKeyDown;
    }

    public static CollectionControlState State(Selector selector) =>
        selector.GetValue(StateProperty) as CollectionControlState ?? CreateState(selector);

    private static CollectionControlState CreateState(Selector selector)
    {
        var state = new CollectionControlState();
        selector.SetValue(StateProperty, state);
        return state;
    }

    private static void OnSelectionChanged(object sender, SelectionChangedEventArgs _)
    {
        if (sender is not Selector selector)
            return;
        var state = State(selector);
        if (state.SuppressSelection || state.Initializing)
            return;

        state.SelectedIndexChanged?.Invoke(selector.SelectedIndex);
        if (state.SelectionChanged is not null)
            state.SelectionChanged(GetSelectedIndices(selector));
    }

    private static void OnItemClick(object sender, MouseButtonEventArgs args)
    {
        if (args.ChangedButton != MouseButton.Left || sender is not Selector selector ||
            args.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(selector, source) is not { } container) return;
        Invoke(selector, selector.ItemContainerGenerator.IndexFromContainer(container));
    }

    private static void OnKeyDown(object sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter && sender is Selector selector)
            Invoke(selector, selector.SelectedIndex);
    }

    private static void Invoke(Selector selector, int index)
    {
        var state = State(selector);
        if (!state.SuppressSelection && !state.Initializing && index >= 0 && index < selector.Items.Count)
            state.ItemClick?.Invoke(index);
    }

    private static IReadOnlyList<int> GetSelectedIndices(Selector selector)
    {
        if (selector is not ListBox listBox)
            return selector.SelectedIndex >= 0 ? [selector.SelectedIndex] : Array.Empty<int>();

        var result = new List<int>(listBox.SelectedItems.Count);
        foreach (var item in listBox.SelectedItems)
        {
            var index = listBox.Items.IndexOf(item);
            if (index >= 0)
                result.Add(index);
        }
        return result;
    }

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "ReactorCollectionState", typeof(CollectionControlState), typeof(CollectionControlEvents),
        new PropertyMetadata(null));
}

internal static class CollectionSelectorPatching
{
    public static void Update(
        Selector selector,
        Optional<int> selectedIndex,
        Action<int>? onSelectedIndexChanged,
        Action<IReadOnlyList<int>>? onSelectionChanged,
        Action<int>? onItemClick,
        bool initializing = false)
    {
        var state = CollectionControlEvents.State(selector);
        state.SelectedIndexChanged = onSelectedIndexChanged;
        state.SelectionChanged = onSelectionChanged;
        state.ItemClick = onItemClick;
        state.ControlledSelectedIndex = selectedIndex;
        state.Initializing = initializing;
        ApplySelection(selector, selectedIndex);
    }

    public static void ApplySelection(Selector selector, Optional<int> selectedIndex)
    {
        if (!selectedIndex.HasValue)
            return;
        var state = CollectionControlEvents.State(selector);
        var target = selectedIndex.GetValueOrDefault(-1);
        if (selector.SelectedIndex == target)
            return;

        state.SuppressSelection = true;
        try
        {
            selector.SelectedIndex = target;
        }
        finally
        {
            state.SuppressSelection = false;
        }
    }

    public static void SetSelectionMode(ListBox listBox, ListViewSelectionMode mode)
    {
        listBox.SelectionMode = mode switch
        {
            ListViewSelectionMode.Multiple => SelectionMode.Multiple,
            ListViewSelectionMode.Extended => SelectionMode.Extended,
            _ => SelectionMode.Single,
        };
    }

    public static void SetSelectionMode(ListBox listBox, ItemsViewSelectionMode mode)
    {
        listBox.SelectionMode = mode switch
        {
            ItemsViewSelectionMode.Multiple => SelectionMode.Multiple,
            _ => SelectionMode.Single,
        };
        if (mode == ItemsViewSelectionMode.None)
            listBox.IsHitTestVisible = false;
        else
            listBox.IsHitTestVisible = true;
    }
}

/// <summary>A WPF ListView with declarative child elements and selected-index callbacks.</summary>
public sealed record ListViewElement(Element[] Items) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public Action<int>? OnItemClick { get; init; }
    public ListViewSelectionMode SelectionMode { get; init; } = ListViewSelectionMode.Single;
    public string? Header { get; init; }
    public Style? ItemContainerStyle { get; init; }
    public IncrementalLoadingTrigger IncrementalLoadingTrigger { get; init; } = IncrementalLoadingTrigger.Edge;
    public Action<IReadOnlyList<int>>? OnSelectionChanged { get; init; }

    public override IReadOnlyList<Element> Children => Items;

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
            OnSelectionChanged, OnItemClick, previous is null);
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

/// <summary>
/// A WPF ListView using a horizontal WrapPanel item host to provide GridView
/// behavior while retaining WPF's selector and item container infrastructure.
/// </summary>
public sealed record GridViewElement(Element[] Items) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public Action<int>? OnItemClick { get; init; }
    public ListViewSelectionMode SelectionMode { get; init; } = ListViewSelectionMode.Single;
    public string? Header { get; init; }
    public Style? ItemContainerStyle { get; init; }
    public IncrementalLoadingTrigger IncrementalLoadingTrigger { get; init; } = IncrementalLoadingTrigger.Edge;
    public Action<IReadOnlyList<int>>? OnSelectionChanged { get; init; }

    public override IReadOnlyList<Element> Children => Items;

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
            OnSelectionChanged, OnItemClick, previous is null);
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

/// <summary>A tabbed WPF approximation of WinUI's FlipView.</summary>
public sealed record FlipViewElement(Element[] Items) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }

    public override IReadOnlyList<Element> Children => Items;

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

/// <summary>A WPF TabControl whose tab headers and contents come from PivotItemData.</summary>
public sealed record PivotElement(PivotItemData[] Items) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public string? Title { get; init; }

    public override IReadOnlyList<Element> Children =>
        Items.Select((item, index) => (Element)new PivotItemElement(item.Header, item.Content)
        {
            Key = $"pivot-{index}",
        }).ToArray();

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

internal sealed record PivotItemElement(string Header, Element Content) : WpfElement
{
    public override IReadOnlyList<Element> Children => [Content];

    internal override FrameworkElement Create() => new TabItem();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        ((TabItem)control).Header = Header;
    }
}
