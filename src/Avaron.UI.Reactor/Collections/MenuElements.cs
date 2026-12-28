using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Avaron.UI.Reactor;

public abstract record IconData;
public sealed record SymbolIconData(string Symbol) : IconData;
public sealed record FontIconData(string Glyph, string? FontFamily = null, double? FontSize = null) : IconData;
public sealed record BitmapIconData(Uri Source, bool ShowAsMonochrome = true) : IconData;
public sealed record PathIconData(string Data) : IconData;
public sealed record ImageIconData(Uri Source) : IconData;

public sealed record KeyboardAcceleratorData(VirtualKey Key, VirtualKeyModifiers Modifiers = VirtualKeyModifiers.None)
{
    public KeyboardAcceleratorData(Key Key, ModifierKeys Modifiers = ModifierKeys.None)
        : this((VirtualKey)KeyInterop.VirtualKeyFromKey(Key), ToVirtualModifiers(Modifiers)) { }

    internal bool Matches(Key key, ModifierKeys modifiers) =>
        Key != VirtualKey.None && (int)Key == KeyInterop.VirtualKeyFromKey(key) && Modifiers == ToVirtualModifiers(modifiers);

    internal static VirtualKeyModifiers ToVirtualModifiers(ModifierKeys modifiers)
    {
        var result = VirtualKeyModifiers.None;
        if ((modifiers & ModifierKeys.Control) != 0) result |= VirtualKeyModifiers.Control;
        if ((modifiers & ModifierKeys.Alt) != 0) result |= VirtualKeyModifiers.Menu;
        if ((modifiers & ModifierKeys.Shift) != 0) result |= VirtualKeyModifiers.Shift;
        if ((modifiers & ModifierKeys.Windows) != 0) result |= VirtualKeyModifiers.Windows;
        return result;
    }
}

public sealed record MenuBarItemData(string Title, MenuFlyoutItemBase[] Items);

public abstract record MenuFlyoutItemBase
{
    public Diagnostics.SourceLocation? CallSite { get; init; }
}

public record MenuFlyoutItemData(string Text, Action? OnClick = null, string? Icon = null) : MenuFlyoutItemBase
{
    public bool IsEnabled { get; init; } = true;
    public IconData? IconElement { get; init; }
    public KeyboardAcceleratorData[]? KeyboardAccelerators { get; init; }
    public string? AccessKey { get; init; }
    public string? Description { get; init; }
}

public sealed record MenuFlyoutSeparatorData() : MenuFlyoutItemBase;

public record MenuFlyoutSubItemData(string Text, MenuFlyoutItemBase[] Items, string? Icon = null) : MenuFlyoutItemBase
{
    public IconData? IconElement { get; init; }
}

public record ToggleMenuFlyoutItemData(
    string Text,
    bool IsChecked = false,
    Action<bool>? OnIsCheckedChanged = null,
    string? Icon = null) : MenuFlyoutItemBase
{
    public IconData? IconElement { get; init; }
}

public record RadioMenuFlyoutItemData(
    string Text,
    string GroupName,
    bool IsChecked = false,
    Action? OnClick = null,
    string? Icon = null) : MenuFlyoutItemBase
{
    public IconData? IconElement { get; init; }
}

internal sealed class MenuItemState
{
    public Action? Click;
    public Action<bool>? CheckedChanged;
    public bool Suppress;
}

internal static class MenuItemStates
{
    private static readonly ConditionalWeakTable<MenuItem, MenuItemState> s_states = new();
    public static MenuItemState Get(MenuItem item) => s_states.GetValue(item, static _ => new MenuItemState());
}

internal sealed record MenuNativeItemElement(MenuFlyoutItemBase Data) : WpfElement
{
    public override IReadOnlyList<Element> Children => Data switch
    {
        MenuFlyoutSubItemData sub => sub.Items.Select(item => (Element)new MenuNativeItemElement(item)).ToArray(),
        _ => Array.Empty<Element>(),
    };

    internal override FrameworkElement Create() => Data is MenuFlyoutSeparatorData ? new Separator() : new MenuItem();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is Separator)
            return;
        var item = (MenuItem)control;
        item.Click -= OnClick;
        item.Checked -= OnChecked;
        item.Unchecked -= OnUnchecked;
        var state = MenuItemStates.Get(item);
        state.Click = null;
        state.CheckedChanged = null;
        state.Suppress = false;
        switch (Data)
        {
            case MenuFlyoutItemData menu:
                item.Header = menu.Text;
                item.IsEnabled = menu.IsEnabled;
                item.IsCheckable = false;
                item.IsChecked = false;
                item.Tag = null;
                item.InputGestureText = menu.KeyboardAccelerators?.FirstOrDefault()?.ToString();
                state.Click = menu.OnClick;
                item.Click += OnClick;
                break;

            case MenuFlyoutSubItemData sub:
                item.Header = sub.Text;
                item.IsEnabled = true;
                item.IsCheckable = false;
                item.IsChecked = false;
                item.InputGestureText = null;
                item.Tag = null;
                item.Click += OnClick;
                break;

            case ToggleMenuFlyoutItemData toggle:
                item.Header = toggle.Text;
                item.IsEnabled = true;
                item.IsCheckable = true;
                item.InputGestureText = null;
                item.Tag = null;
                state.CheckedChanged = toggle.OnIsCheckedChanged;
                state.Suppress = true;
                item.IsChecked = toggle.IsChecked;
                state.Suppress = false;
                item.Checked += OnChecked;
                item.Unchecked += OnUnchecked;
                break;

            case RadioMenuFlyoutItemData radio:
                item.Header = radio.Text;
                item.IsEnabled = true;
                item.IsCheckable = true;
                item.IsChecked = radio.IsChecked;
                item.Tag = radio.GroupName;
                item.InputGestureText = null;
                state.Click = radio.OnClick;
                item.Click += OnClick;
                break;
        }
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is not MenuItem item)
            return;
        item.Click -= OnClick;
        item.Checked -= OnChecked;
        item.Unchecked -= OnUnchecked;
        var state = MenuItemStates.Get(item);
        state.Click = null;
        state.CheckedChanged = null;
        state.Suppress = false;
    }

    private static void OnClick(object sender, RoutedEventArgs _)
    {
        if (sender is MenuItem item)
            MenuItemStates.Get(item).Click?.Invoke();
    }

    private static void OnChecked(object sender, RoutedEventArgs _)
    {
        if (sender is MenuItem item)
        {
            var state = MenuItemStates.Get(item);
            if (!state.Suppress) state.CheckedChanged?.Invoke(true);
        }
    }

    private static void OnUnchecked(object sender, RoutedEventArgs _)
    {
        if (sender is MenuItem item)
        {
            var state = MenuItemStates.Get(item);
            if (!state.Suppress) state.CheckedChanged?.Invoke(false);
        }
    }
}

internal sealed record MenuBarEntryElement(
    MenuBarItemData Data,
    int Index) : WpfElement
{
    public override IReadOnlyList<Element> Children =>
        Data.Items.Select(item => (Element)new MenuNativeItemElement(item)).ToArray();

    internal override FrameworkElement Create() => new MenuItem();
    internal override void Patch(FrameworkElement control, Element? previous) =>
        ((MenuItem)control).Header = Data.Title;
}

/// <summary>A WPF Menu populated from declarative menu data.</summary>
public sealed record MenuBarElement(MenuBarItemData[] Items) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public override IReadOnlyList<Element> Children =>
        Items.Select((item, index) => (Element)new MenuBarEntryElement(item, index)
        {
            Key = $"menu-{index}-{item.Title}",
        }).ToArray();

    internal override FrameworkElement Create() => new Menu();
    internal override void Patch(FrameworkElement control, Element? previous) { }
}

/// <summary>Wraps a target in a WPF ContextMenu populated from menu data.</summary>
public sealed record MenuFlyoutElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Element Target { get; init; }
    public MenuFlyoutItemBase[] Items { get; init; }

    public MenuFlyoutElement(Element Target, MenuFlyoutItemBase[] Items)
    {
        this.Target = Target ?? throw new ArgumentNullException(nameof(Target));
        this.Items = Items ?? throw new ArgumentNullException(nameof(Items));
    }

    public void Deconstruct(out Element Target, out MenuFlyoutItemBase[] Items) =>
        (Target, Items) = (this.Target, this.Items);

    public override IReadOnlyList<Element> Children => [Target];

    internal override FrameworkElement Create() => new ContentControl();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        // The reconciler assigns Target to ContentControl.Content.  Rebuild the
        // context menu from immutable data so callback updates are immediate.
        var host = (ContentControl)control;
        if (host.ContextMenu is { } previousMenu)
            MenuNativeBuilder.ReleaseContextMenu(previousMenu);
        host.ContextMenu = MenuNativeBuilder.CreateContextMenu(Items);
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is ContentControl host && host.ContextMenu is { } menu)
        {
            MenuNativeBuilder.ReleaseContextMenu(menu);
            host.ContextMenu = null;
        }
    }
}

/// <summary>Standalone menu item collection, useful as a ContentControl slot.</summary>
public sealed record MenuFlyoutContentElement(MenuFlyoutItemBase[] Items) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public FlyoutPlacementMode Placement { get; init; } = FlyoutPlacementMode.Auto;
    public override IReadOnlyList<Element> Children =>
        Items.Select(item => (Element)new MenuNativeItemElement(item)).ToArray();

    internal override FrameworkElement Create() => new ContextMenu();
    internal override void Patch(FrameworkElement control, Element? previous) =>
        ((ContextMenu)control).Placement = Placement switch
        {
            FlyoutPlacementMode.Left => PlacementMode.Left,
            FlyoutPlacementMode.Right => PlacementMode.Right,
            FlyoutPlacementMode.Top => PlacementMode.Top,
            _ => PlacementMode.Bottom,
        };

    internal override void Release(FrameworkElement control)
    {
        if (control is ContextMenu menu)
        {
            menu.IsOpen = false;
            menu.Items.Clear();
        }
    }
}

internal static class MenuNativeBuilder
{
    private sealed class ContextMenuState
    {
        private readonly List<Action> _cleanup = [];

        public void Add(Action cleanup) => _cleanup.Add(cleanup);

        public void Dispose()
        {
            for (var i = _cleanup.Count - 1; i >= 0; --i)
                _cleanup[i]();
            _cleanup.Clear();
        }
    }

    private static readonly ConditionalWeakTable<ContextMenu, ContextMenuState> States = new();

    public static ContextMenu CreateContextMenu(IEnumerable<MenuFlyoutItemBase> items)
    {
        var menu = new ContextMenu();
        var state = States.GetOrCreateValue(menu);
        foreach (var item in items)
            menu.Items.Add(CreateItem(item, state));
        return menu;
    }

    public static void ReleaseContextMenu(ContextMenu menu)
    {
        if (States.TryGetValue(menu, out var state))
        {
            state.Dispose();
            States.Remove(menu);
        }
        menu.IsOpen = false;
        menu.Items.Clear();
    }

    private static object CreateItem(MenuFlyoutItemBase data, ContextMenuState state)
    {
        if (data is MenuFlyoutSeparatorData)
            return new Separator();

        var item = new MenuItem();
        switch (data)
        {
            case MenuFlyoutItemData menu:
                item.Header = menu.Text;
                item.IsEnabled = menu.IsEnabled;
                RoutedEventHandler click = (_, _) => menu.OnClick?.Invoke();
                item.Click += click;
                state.Add(() => item.Click -= click);
                break;
            case MenuFlyoutSubItemData sub:
                item.Header = sub.Text;
                foreach (var child in sub.Items)
                    item.Items.Add(CreateItem(child, state));
                break;
            case ToggleMenuFlyoutItemData toggle:
                item.Header = toggle.Text;
                item.IsCheckable = true;
                item.IsChecked = toggle.IsChecked;
                RoutedEventHandler checkedHandler = (_, _) => toggle.OnIsCheckedChanged?.Invoke(true);
                RoutedEventHandler uncheckedHandler = (_, _) => toggle.OnIsCheckedChanged?.Invoke(false);
                item.Checked += checkedHandler;
                item.Unchecked += uncheckedHandler;
                state.Add(() => item.Checked -= checkedHandler);
                state.Add(() => item.Unchecked -= uncheckedHandler);
                break;
            case RadioMenuFlyoutItemData radio:
                item.Header = radio.Text;
                item.IsCheckable = true;
                item.IsChecked = radio.IsChecked;
                RoutedEventHandler radioClick = (_, _) => radio.OnClick?.Invoke();
                item.Click += radioClick;
                state.Add(() => item.Click -= radioClick);
                break;
        }
        return item;
    }
}
