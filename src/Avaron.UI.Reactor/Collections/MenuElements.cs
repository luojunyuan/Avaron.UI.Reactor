using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Avaron.UI.Reactor;

public abstract record IconData;
public sealed record SymbolIconData(string Symbol) : IconData;
public sealed record FontIconData(string Glyph, string? FontFamily = null, double? FontSize = null) : IconData;
public sealed record BitmapIconData(Uri Source, bool ShowAsMonochrome = true) : IconData;
public sealed record PathIconData(string Data) : IconData;
public sealed record ImageIconData(Uri Source) : IconData;

public sealed record KeyboardAcceleratorData(Key Key, ModifierKeys Modifiers = ModifierKeys.None);

public sealed record MenuBarItemData(string Title, MenuFlyoutItemBase[] Items);

public abstract record MenuFlyoutItemBase;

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
        switch (Data)
        {
            case MenuFlyoutItemData menu:
                item.Header = menu.Text;
                item.IsEnabled = menu.IsEnabled;
                item.IsCheckable = false;
                item.InputGestureText = menu.KeyboardAccelerators?.FirstOrDefault()?.ToString();
                var state = MenuItemStates.Get(item);
                state.Click = menu.OnClick;
                state.CheckedChanged = null;
                if (previous is null)
                    item.Click += OnClick;
                break;

            case MenuFlyoutSubItemData sub:
                item.Header = sub.Text;
                item.IsEnabled = true;
                item.IsCheckable = false;
                if (previous is null)
                    item.Click += OnClick;
                MenuItemStates.Get(item).Click = null;
                break;

            case ToggleMenuFlyoutItemData toggle:
                item.Header = toggle.Text;
                item.IsEnabled = true;
                item.IsCheckable = true;
                var toggleState = MenuItemStates.Get(item);
                toggleState.CheckedChanged = toggle.OnIsCheckedChanged;
                toggleState.Click = null;
                toggleState.Suppress = true;
                item.IsChecked = toggle.IsChecked;
                toggleState.Suppress = false;
                if (previous is null)
                {
                    item.Checked += OnChecked;
                    item.Unchecked += OnUnchecked;
                }
                break;

            case RadioMenuFlyoutItemData radio:
                item.Header = radio.Text;
                item.IsEnabled = true;
                item.IsCheckable = true;
                item.IsChecked = radio.IsChecked;
                item.Tag = radio.GroupName;
                var radioState = MenuItemStates.Get(item);
                radioState.Click = radio.OnClick;
                radioState.CheckedChanged = null;
                if (previous is null)
                    item.Click += OnClick;
                break;
        }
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
    public Element Target { get; init; }
    public MenuFlyoutItemBase[] Items { get; init; }

    public MenuFlyoutElement(Element Target, MenuFlyoutItemBase[] Items)
    {
        this.Target = Target ?? throw new ArgumentNullException(nameof(Target));
        this.Items = Items ?? throw new ArgumentNullException(nameof(Items));
    }

    public override IReadOnlyList<Element> Children => [Target];

    internal override FrameworkElement Create() => new ContentControl();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        // The reconciler assigns Target to ContentControl.Content.  Rebuild the
        // context menu from immutable data so callback updates are immediate.
        var host = (ContentControl)control;
        host.ContextMenu = MenuNativeBuilder.CreateContextMenu(Items);
    }
}

/// <summary>Standalone menu item collection, useful as a ContentControl slot.</summary>
public sealed record MenuFlyoutContentElement(MenuFlyoutItemBase[] Items) : WpfElement
{
    public override IReadOnlyList<Element> Children =>
        Items.Select(item => (Element)new MenuNativeItemElement(item)).ToArray();

    internal override FrameworkElement Create() => new ContextMenu();
    internal override void Patch(FrameworkElement control, Element? previous) { }
}

internal static class MenuNativeBuilder
{
    public static ContextMenu CreateContextMenu(IEnumerable<MenuFlyoutItemBase> items)
    {
        var menu = new ContextMenu();
        foreach (var item in items)
            menu.Items.Add(CreateItem(item));
        return menu;
    }

    private static object CreateItem(MenuFlyoutItemBase data)
    {
        if (data is MenuFlyoutSeparatorData)
            return new Separator();

        var item = new MenuItem();
        switch (data)
        {
            case MenuFlyoutItemData menu:
                item.Header = menu.Text;
                item.IsEnabled = menu.IsEnabled;
                item.Click += (_, _) => menu.OnClick?.Invoke();
                break;
            case MenuFlyoutSubItemData sub:
                item.Header = sub.Text;
                foreach (var child in sub.Items)
                    item.Items.Add(CreateItem(child));
                break;
            case ToggleMenuFlyoutItemData toggle:
                item.Header = toggle.Text;
                item.IsCheckable = true;
                item.IsChecked = toggle.IsChecked;
                item.Checked += (_, _) => toggle.OnIsCheckedChanged?.Invoke(true);
                item.Unchecked += (_, _) => toggle.OnIsCheckedChanged?.Invoke(false);
                break;
            case RadioMenuFlyoutItemData radio:
                item.Header = radio.Text;
                item.IsCheckable = true;
                item.IsChecked = radio.IsChecked;
                item.Click += (_, _) => radio.OnClick?.Invoke();
                break;
        }
        return item;
    }
}
