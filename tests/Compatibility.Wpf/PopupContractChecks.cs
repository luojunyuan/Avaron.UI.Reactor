using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Reflection;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

internal static class PopupContractChecks
{
    private sealed class SingleElement(Element element) : Component
    {
        public override Element Render() => element;
    }

    public static async Task RunAsync(ReactorHost host)
    {
        VerifyPublicShapes();
        await VerifyFlyoutLifecycle(host);
        await VerifyMenuFlyoutContent(host);
        await VerifyMenuFlyout(host);
        await VerifySwipeLifecycle(host);
    }

    private static void VerifyPublicShapes()
    {
        var content = TextBlock("content");
        var contentFlyout = new ContentFlyoutElement(content) { Placement = FlyoutPlacementMode.Right };
        contentFlyout.Deconstruct(out var deconstructedContent);
        Check(ReferenceEquals(content, deconstructedContent) && contentFlyout.Placement == FlyoutPlacementMode.Right,
            "ContentFlyoutElement did not preserve its content and placement.");

        var items = new MenuFlyoutItemBase[] { MenuItem("Open") };
        var target = Button("target");
        var menuFlyout = new MenuFlyoutElement(target, items);
        var (deconstructedTarget, deconstructedItems) = menuFlyout;
        Check(ReferenceEquals(target, deconstructedTarget) && ReferenceEquals(items, deconstructedItems),
            "MenuFlyoutElement did not expose its target and items deconstructor.");

        var passThrough = TextBlock("pass-through");
        var flyout = Flyout(Button("target"), contentFlyout).OverlayInputPassThroughElement(passThrough);
        Check(ReferenceEquals(flyout.OverlayInputPassThroughElement, passThrough),
            "FlyoutElement did not preserve OverlayInputPassThroughElement.");

        var item = MenuItem("Call site");
        Check(item.CallSite is null, "MenuFlyoutItemBase did not expose CallSite.");
        var swipe = SwipeItem("Delete");
        Check(swipe.IconSource is null && swipe.BehaviorOnInvoked == SwipeBehaviorOnInvoked.Auto,
            "SwipeItemData WPF defaults changed.");
    }

    private static async Task VerifyFlyoutLifecycle(ReactorHost host)
    {
        var opened = 0;
        var closed = 0;
        var element = Flyout(Button("Launch"), ContentFlyout(TextBlock("Details")) with
        {
            Placement = FlyoutPlacementMode.Right,
        }).Opened(() => opened++).Closed(() => closed++);
        host.Mount(new SingleElement(element));
        await host.WaitForIdleAsync();
        var root = host.Content as Border ?? throw new InvalidOperationException("Flyout did not mount its border.");
        var target = root.Child as Button ?? throw new InvalidOperationException("Flyout did not mount its target.");
        target.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await host.WaitForIdleAsync();
        Check(opened == 1, "Flyout did not open from its target click.");

        host.Mount(new SingleElement(TextBlock("replacement")));
        await host.WaitForIdleAsync();
        Check(closed <= 1, "Flyout raised duplicate close notifications during unmount.");
        target.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(opened == 1, "A released flyout retained its target click subscription.");
    }

    private static async Task VerifyMenuFlyoutContent(ReactorHost host)
    {
        var firstClicks = 0;
        var toggleChanges = 0;
        var menu = MenuItems(FlyoutPlacementMode.Top,
            MenuItem("Open", () => firstClicks++),
            ToggleMenuItem("Pin", onIsCheckedChanged: value => { if (value) toggleChanges++; }));
        var flyout = Flyout(Button("menu"), menu);
        var root = await Mount<Border>(host, flyout);
        var native = GetFlyoutMenu(root);
        Check(native.Placement == PlacementMode.Top && native.Items.Count == 2,
            $"MenuFlyoutContentElement did not map placement or item count ({native.Placement}, {native.Items.Count}).");
        var open = (MenuItem)native.Items[0];
        var pin = (MenuItem)native.Items[1];
        open.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        pin.IsChecked = true;
        Check(firstClicks == 1 && toggleChanges == 1, "MenuFlyoutContentElement callbacks did not fire.");

        var updatedClicks = 0;
        host.Mount(new SingleElement(Flyout(Button("menu"), MenuItems(FlyoutPlacementMode.Right,
            MenuItem("Updated", () => updatedClicks++),
            ToggleMenuItem("Pin", isChecked: false)))));
        await host.WaitForIdleAsync();
        var updatedMenu = GetFlyoutMenu((Border)host.Content);
        Check(updatedMenu.Placement == PlacementMode.Right && updatedMenu.Items.Count == 2,
            "MenuFlyoutContentElement did not update its native menu.");
        open.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        ((MenuItem)updatedMenu.Items[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Check(firstClicks == 1 && updatedClicks == 1,
            "MenuFlyoutContentElement retained a stale callback after update.");

        var released = (MenuItem)updatedMenu.Items[0];
        host.Mount(new SingleElement(TextBlock("released-menu")));
        await host.WaitForIdleAsync();
        released.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Check(updatedClicks == 1, "MenuFlyoutContentElement retained callbacks after release.");
    }

    private static async Task VerifyMenuFlyout(ReactorHost host)
    {
        var oldClicks = 0;
        var old = MenuFlyout(Button("Target"), MenuItem("Old", () => oldClicks++));
        var hostControl = await Mount<ContentControl>(host, old);
        var oldMenu = hostControl.ContextMenu ?? throw new InvalidOperationException("MenuFlyout did not create a ContextMenu.");
        var oldItem = (MenuItem)oldMenu.Items[0];
        oldItem.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Check(oldClicks == 1, "MenuFlyout item callback did not fire.");

        var newClicks = 0;
        host.Mount(new SingleElement(MenuFlyout(Button("Target"), MenuItem("New", () => newClicks++))));
        await host.WaitForIdleAsync();
        var current = (ContentControl)host.Content;
        var newMenu = current.ContextMenu ?? throw new InvalidOperationException("Updated MenuFlyout lost its ContextMenu.");
        oldItem.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        ((MenuItem)newMenu.Items[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Check(oldClicks == 1 && newClicks == 1, "MenuFlyout did not replace callbacks on update.");

        var releasedItem = (MenuItem)newMenu.Items[0];
        host.Mount(new SingleElement(TextBlock("released-flyout")));
        await host.WaitForIdleAsync();
        releasedItem.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Check(newClicks == 1, "MenuFlyout retained callbacks after release.");
    }

    private static async Task VerifySwipeLifecycle(ReactorHost host)
    {
        var oldInvoked = 0;
        var swipeElement = SwipeControl(TextBlock("row"), [
            SwipeItem("Delete", () => oldInvoked++) with { BehaviorOnInvoked = SwipeBehaviorOnInvoked.RemainOpen },
        ]);
        var swipe = await Mount<SwipeControl>(host, swipeElement);
        swipe.RevealLeft();
        var panel = swipe.Children.OfType<StackPanel>().Single();
        var oldButton = (Button)panel.Children[0];
        oldButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(oldInvoked == 1 && panel.Visibility == Visibility.Visible,
            "SwipeItemData did not invoke its action or honor RemainOpen.");

        var newInvoked = 0;
        host.Mount(new SingleElement(SwipeControl(TextBlock("row"), [SwipeItem("Updated", () => newInvoked++)])));
        await host.WaitForIdleAsync();
        oldButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var updatedSwipe = host.Content as SwipeControl
            ?? throw new InvalidOperationException("Updated SwipeControl was not mounted.");
        updatedSwipe.RevealLeft();
        var newPanel = updatedSwipe.Children.OfType<StackPanel>().Single();
        ((Button)newPanel.Children[0]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(oldInvoked == 1 && newInvoked == 1, "SwipeControl retained a stale action after update.");

        var releasedButton = (Button)newPanel.Children[0];
        host.Mount(new SingleElement(TextBlock("released-swipe")));
        await host.WaitForIdleAsync();
        releasedButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(newInvoked == 1, "SwipeControl retained action handlers after release.");
    }

    private static async Task<T> Mount<T>(ReactorHost host, Element element) where T : class
    {
        host.Mount(new SingleElement(element));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return host.Content as T ?? throw new InvalidOperationException(
            $"Expected {typeof(T).Name}, got {host.Content?.GetType().Name ?? "null"}.");
    }

    private static ContextMenu GetFlyoutMenu(Border root)
    {
        var field = root.GetType().GetField("Menu", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Flyout anchor did not expose a menu field.");
        return field.GetValue(root) as ContextMenu
            ?? throw new InvalidOperationException("Flyout did not create a ContextMenu.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
