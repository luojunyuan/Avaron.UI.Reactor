using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Avaron.UI.Reactor.Layout;

namespace Avaron.UI.Reactor;

/// <summary>
/// Fluent mappings whose WinUI native type has a direct WPF peer.  The action
/// runs after the descriptor's children have been reconciled, so callers can
/// inspect and configure the live WPF control without replacing it.
/// </summary>
public static partial class ElementExtensions
{
    public static ItemsViewElement<T> Set<T>(this ItemsViewElement<T> element, Action<ListBox> configure) =>
        element.ConfigureNative(control => configure((ListBox)control));
    public static TemplatedListViewElement<T> Set<T>(this TemplatedListViewElement<T> element, Action<ListView> configure) =>
        element.ConfigureNative(control => configure((ListView)control));
    public static TemplatedGridViewElement<T> Set<T>(this TemplatedGridViewElement<T> element, Action<ListView> configure) =>
        element.ConfigureNative(control => configure((ListView)control));
    public static TemplatedFlipViewElement<T> Set<T>(this TemplatedFlipViewElement<T> element, Action<TabControl> configure) =>
        element.ConfigureNative(control => configure((TabControl)control));
    public static TemplatedTreeViewElement<T> Set<T>(this TemplatedTreeViewElement<T> element, Action<TreeView> configure) =>
        element.ConfigureNative(control => configure((TreeView)control));
    public static LazyHStackElement<T> Set<T>(this LazyHStackElement<T> element, Action<ScrollViewer> configure) =>
        element.ConfigureNative(control => configure((ScrollViewer)control));
    public static LazyVStackElement<T> Set<T>(this LazyVStackElement<T> element, Action<ScrollViewer> configure) =>
        element.ConfigureNative(control => configure((ScrollViewer)control));

    public static CommandBarElement Set(this CommandBarElement element, Action<ToolBar> configure) =>
        element.ConfigureNative(control => configure((ToolBar)control));
    public static CommandBarFlyoutElement Set(this CommandBarFlyoutElement element, Action<Border> configure) =>
        element.ConfigureNative(control => configure((Border)control));
    public static FlexElement Set(this FlexElement element, Action<FlexPanel> configure) =>
        element.ConfigureNative(control => configure((FlexPanel)control));
    public static FlipViewElement Set(this FlipViewElement element, Action<TabControl> configure) =>
        element.ConfigureNative(control => configure((TabControl)control));
    public static CanvasElement Set(this CanvasElement element, Action<Canvas> configure) =>
        element.ConfigureNative(control => configure((Canvas)control));
    public static GridViewElement Set(this GridViewElement element, Action<ListView> configure) =>
        element.ConfigureNative(control => configure((ListView)control));
    public static ListViewElement Set(this ListViewElement element, Action<ListView> configure) =>
        element.ConfigureNative(control => configure((ListView)control));
    public static ViewboxElement Set(this ViewboxElement element, Action<Viewbox> configure) =>
        element.ConfigureNative(control => configure((Viewbox)control));
    public static WrapGridElement Set(this WrapGridElement element, Action<WrapPanel> configure) =>
        element.ConfigureNative(control => configure((WrapPanel)control));
    public static TreeViewElement Set(this TreeViewElement element, Action<TreeView> configure) =>
        element.ConfigureNative(control => configure((TreeView)control));
    public static TabViewElement Set(this TabViewElement element, Action<TabControl> configure) =>
        element.ConfigureNative(control => configure((TabControl)control));
    public static ItemContainerElement Set(this ItemContainerElement element, Action<ContentControl> configure) =>
        element.ConfigureNative(control => configure((ContentControl)control));
    public static IconElement Set(this IconElement element, Action<Viewbox> configure) =>
        element.ConfigureNative(control => configure((Viewbox)control));
    public static MenuBarElement Set(this MenuBarElement element, Action<Menu> configure) =>
        element.ConfigureNative(control => configure((Menu)control));
    public static MenuFlyoutElement Set(this MenuFlyoutElement element, Action<ContentControl> configure) =>
        element.ConfigureNative(control => configure((ContentControl)control));
    public static InfoBadgeElement Set(this InfoBadgeElement element, Action<Border> configure) =>
        element.ConfigureNative(control => configure((Border)control));
    public static InfoBarElement Set(this InfoBarElement element, Action<Border> configure) =>
        element.ConfigureNative(control => configure((Border)control));
    public static ProgressRingElement Set(this ProgressRingElement element, Action<Control> configure) =>
        element.ConfigureNative(control => configure((Control)control));
    public static PersonPictureElement Set(this PersonPictureElement element, Action<Border> configure) =>
        element.ConfigureNative(control => configure((Border)control));
    public static PivotElement Set(this PivotElement element, Action<TabControl> configure) =>
        element.ConfigureNative(control => configure((TabControl)control));
    public static DropDownButtonElement Set(this DropDownButtonElement element, Action<Border> configure) =>
        element.ConfigureNative(control => configure((Border)control));
    public static SplitButtonElement Set(this SplitButtonElement element, Action<Border> configure) =>
        element.ConfigureNative(control => configure((Border)control));
    public static ToggleSplitButtonElement Set(this ToggleSplitButtonElement element, Action<Border> configure) =>
        element.ConfigureNative(control => configure((Border)control));

    public static HyperlinkButtonElement TextLink(this HyperlinkButtonElement element) =>
        element.ConfigureNative(control => ApplyTextLink((Button)control));

    public static DropDownButtonElement AccentButton(this DropDownButtonElement element) =>
        element.ConfigureNative(control => ApplyAccentDescendants(control));
    public static DropDownButtonElement SubtleButton(this DropDownButtonElement element) =>
        element.ConfigureNative(control => ApplySubtleDescendants(control));
    public static SplitButtonElement AccentButton(this SplitButtonElement element) =>
        element.ConfigureNative(control => ApplyAccentDescendants(control));
    public static SplitButtonElement SubtleButton(this SplitButtonElement element) =>
        element.ConfigureNative(control => ApplySubtleDescendants(control));
    public static ToggleSplitButtonElement AccentButton(this ToggleSplitButtonElement element) =>
        element.ConfigureNative(control => ApplyAccentDescendants(control));
    public static ToggleSplitButtonElement SubtleButton(this ToggleSplitButtonElement element) =>
        element.ConfigureNative(control => ApplySubtleDescendants(control));

    public static HyperlinkButtonElement Command(this HyperlinkButtonElement element, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return element with
        {
            Content = command.Label,
            OnClick = () => Factories.InvokeCommand(command),
            IsEnabled = command.IsEnabled,
            Command = command,
        };
    }

    public static RepeatButtonElement Command(this RepeatButtonElement element, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return element with
        {
            Label = command.Label,
            OnClick = () => Factories.InvokeCommand(command),
            IsEnabled = command.IsEnabled,
            Command = command,
        };
    }

    public static ToggleButtonElement Command(this ToggleButtonElement element, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return element with
        {
            Label = command.Label,
            IsEnabled = command.IsEnabled,
            Command = command,
        };
    }

    private static void ApplyAccentDescendants(FrameworkElement root)
    {
        foreach (var control in Descendants<Control>(root))
        {
            control.Background = SystemColors.HighlightBrush;
            control.Foreground = SystemColors.HighlightTextBrush;
        }
    }

    private static void ApplySubtleDescendants(FrameworkElement root)
    {
        foreach (var control in Descendants<Control>(root))
        {
            control.Background = Brushes.Transparent;
            if (control is Control button)
                button.BorderThickness = new Thickness(0);
        }
    }

    private static void ApplyTextLink(Button button)
    {
        button.Background = Brushes.Transparent;
        button.Foreground = SystemColors.HotTrackBrush;
        button.BorderThickness = new Thickness(0);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T value)
            yield return value;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            foreach (var child in Descendants<T>(VisualTreeHelper.GetChild(root, i)))
                yield return child;
        }
    }
}
