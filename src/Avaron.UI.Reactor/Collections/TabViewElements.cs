using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Avaron.UI.Reactor;

public enum TabViewWidthMode
{
    Equal,
    SizeToContent,
    Compact,
}

public enum TabViewCloseButtonOverlayMode
{
    Auto,
    OnPointerOver,
    Always,
}

/// <summary>Data used to create a TabView tab.</summary>
public sealed record TabViewItemData(string Header, Element Content)
{
    public string? Icon { get; init; }
    public bool IsClosable { get; init; } = true;
    public bool IsPinnable { get; init; }
    public bool IsPinned { get; init; }
    public string? PinAutomationName { get; init; }
    public string? PinAutomationId { get; init; }
    public Action? OnPinRequested { get; init; }
}

internal sealed record TabViewItemElement(
    TabViewItemData Data,
    int Index,
    Action<int>? OnClose,
    Action? OnPin) : WpfElement
{
    public override IReadOnlyList<Element> Children => [Data.Content];

    internal override FrameworkElement Create() => new TabItem();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var tab = (TabItem)control;
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock
        {
            Text = Data.Header,
            VerticalAlignment = VerticalAlignment.Center,
        });

        if (Data.IsPinnable)
        {
            var pin = new Button
            {
                Content = Data.IsPinned ? "📌" : "📍",
                Padding = new Thickness(2, 0, 2, 0),
                Margin = new Thickness(4, 0, 0, 0),
                ToolTip = Data.PinAutomationName,
            };
            pin.Click += (_, _) => OnPin?.Invoke();
            header.Children.Add(pin);
        }

        if (Data.IsClosable)
        {
            var close = new Button
            {
                Content = "×",
                Padding = new Thickness(2, 0, 2, 0),
                Margin = new Thickness(4, 0, 0, 0),
                ToolTip = "Close",
            };
            close.Click += (_, _) => OnClose?.Invoke(Index);
            header.Children.Add(close);
        }

        tab.Header = header;
    }
}

/// <summary>WPF TabControl implementation of the preview.19 TabView surface.</summary>
public sealed record TabViewElement(TabViewItemData[] Tabs) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public Action<int>? OnTabCloseRequested { get; init; }
    public Action? OnAddTabButtonClick { get; init; }
    public bool IsAddTabButtonVisible { get; init; }
    public TabViewWidthMode TabWidthMode { get; init; } = TabViewWidthMode.Equal;
    public TabViewCloseButtonOverlayMode CloseButtonOverlayMode { get; init; } = TabViewCloseButtonOverlayMode.Auto;
    public bool CanDragTabs { get; init; }
    public bool CanReorderTabs { get; init; }
    public bool AllowDropTabs { get; init; }
    public Element? TabStripHeader { get; init; }
    public Element? TabStripFooter { get; init; }
    public bool FillContentArea { get; init; }
    public Action<int>? OnTabDragStarting { get; init; }
    public Action<int, bool>? OnTabDragCompleted { get; init; }

    public override IReadOnlyList<Element> Children =>
        [
            .. (TabStripHeader is null ? Array.Empty<Element>() : [TabStripHeader]),
            .. Tabs.Select((tab, index) => (Element)new TabViewItemElement(
                tab, index, OnTabCloseRequested, tab.OnPinRequested)
            {
                Key = $"tab-{index}-{tab.Header}",
            }),
            .. (TabStripFooter is null ? Array.Empty<Element>() : [TabStripFooter]),
        ];

    internal override FrameworkElement Create()
    {
        var tabs = new TabControl();
        tabs.SelectionChanged += OnSelectionChanged;
        tabs.PreviewMouseMove += OnPreviewMouseMove;
        tabs.PreviewMouseUp += OnPreviewMouseUp;
        tabs.KeyDown += OnKeyDown;
        return tabs;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var tabs = (TabControl)control;
        var state = TabViewState.Get(tabs);
        state.SelectedChanged = OnSelectedIndexChanged;
        state.Controlled = SelectedIndex;
        state.CloseRequested = OnTabCloseRequested;
        state.AddRequested = OnAddTabButtonClick;
        state.DragStarting = OnTabDragStarting;
        state.DragCompleted = OnTabDragCompleted;
        state.Initializing = previous is null;
        ApplySelection(tabs, state, SelectedIndex);
        tabs.AllowDrop = AllowDropTabs;
        tabs.VerticalAlignment = FillContentArea ? VerticalAlignment.Stretch : VerticalAlignment.Top;
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is TabControl tabs)
        {
            var state = TabViewState.Get(tabs);
            ApplySelection(tabs, state, SelectedIndex);
            state.Initializing = false;
        }
    }

    private static void ApplySelection(TabControl tabs, TabViewControlState state, Optional<int> selected)
    {
        if (!selected.HasValue || tabs.SelectedIndex == selected.GetValueOrDefault(-1)) return;
        state.Suppress = true;
        try { tabs.SelectedIndex = selected.GetValueOrDefault(-1); }
        finally { state.Suppress = false; }
    }

    private static void OnSelectionChanged(object sender, SelectionChangedEventArgs _)
    {
        if (sender is not TabControl tabs) return;
        var state = TabViewState.Get(tabs);
        if (!state.Suppress && !state.Initializing) state.SelectedChanged?.Invoke(tabs.SelectedIndex);
    }

    private static void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is TabControl tabs && e.Key == System.Windows.Input.Key.T &&
            (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            TabViewState.Get(tabs).AddRequested?.Invoke();
            e.Handled = true;
        }
    }

    private static void OnPreviewMouseMove(object sender, MouseEventArgs _)
    {
        if (sender is TabControl tabs && Mouse.LeftButton == MouseButtonState.Pressed)
        {
            var state = TabViewState.Get(tabs);
            if (state.DragStarting is null) return;
            state.DragStarting(tabs.SelectedIndex);
        }
    }

    private static void OnPreviewMouseUp(object sender, MouseButtonEventArgs _)
    {
        if (sender is TabControl tabs)
            TabViewState.Get(tabs).DragCompleted?.Invoke(tabs.SelectedIndex, false);
    }
}

internal sealed class TabViewControlState
{
    public bool Suppress;
    public Optional<int> Controlled;
    public Action<int>? SelectedChanged;
    public Action<int>? CloseRequested;
    public Action? AddRequested;
    public Action<int>? DragStarting;
    public Action<int, bool>? DragCompleted;
    public bool Initializing;
}

internal static class TabViewState
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TabControl, TabViewControlState> s_states = new();
    public static TabViewControlState Get(TabControl tabs) => s_states.GetValue(tabs, static _ => new TabViewControlState());
}
