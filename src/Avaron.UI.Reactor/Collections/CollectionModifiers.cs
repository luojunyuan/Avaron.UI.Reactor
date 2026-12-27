using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor;

public static partial class ElementExtensions
{
    public static FlexElement FlexPadding(this FlexElement el, double horizontal, double vertical) =>
        el with { FlexPadding = new Thickness(horizontal, vertical, horizontal, vertical) };
    public static FlexElement FlexPadding(this FlexElement el, double left, double top, double right, double bottom) =>
        el with { FlexPadding = new Thickness(left, top, right, bottom) };
    public static FlexElement FlexPadding(this FlexElement el, double uniform) =>
        el with { FlexPadding = new Thickness(uniform) };
    public static FlipViewElement SelectedIndexChanged(this FlipViewElement el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static GridViewElement ItemClick(this GridViewElement el, Action<int> handler) =>
        el with { OnItemClick = handler };
    public static GridViewElement SelectedIndexChanged(this GridViewElement el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static GridViewElement SelectionChanged(this GridViewElement el, Action<IReadOnlyList<int>> handler) =>
        el with { OnSelectionChanged = handler };
    public static ItemsViewElement<T> ItemInvoked<T>(this ItemsViewElement<T> el, Action<T> handler) =>
        el with { OnItemInvoked = handler, IsItemInvokedEnabled = true };
    public static ItemsViewElement<T> SelectionChanged<T>(this ItemsViewElement<T> el, Action<IReadOnlyList<T>> handler) =>
        el with { OnSelectionChanged = handler };
    public static ListViewElement ItemClick(this ListViewElement el, Action<int> handler) =>
        el with { OnItemClick = handler };
    public static ListViewElement SelectedIndexChanged(this ListViewElement el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static ListViewElement SelectionChanged(this ListViewElement el, Action<IReadOnlyList<int>> handler) =>
        el with { OnSelectionChanged = handler };
    public static PivotElement SelectedIndexChanged(this PivotElement el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static TabViewElement AddTabButtonClick(this TabViewElement el, Action handler) =>
        el with { OnAddTabButtonClick = handler };
    public static TabViewElement FillContentArea(this TabViewElement el, bool fill = true) =>
        el with { FillContentArea = fill };
    public static TabViewElement SelectedIndexChanged(this TabViewElement el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static TabViewElement TabCloseRequested(this TabViewElement el, Action<int> handler) =>
        el with { OnTabCloseRequested = handler };
    public static TabViewElement TabDragCompleted(this TabViewElement el, Action<int, bool> handler) =>
        el with { OnTabDragCompleted = handler };
    public static TabViewElement TabDragStarting(this TabViewElement el, Action<int> handler) =>
        el with { OnTabDragStarting = handler };
    public static TemplatedFlipViewElement<T> SelectedIndexChanged<T>(this TemplatedFlipViewElement<T> el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static TemplatedGridViewElement<T> ItemClick<T>(this TemplatedGridViewElement<T> el, Action<T> handler) =>
        el with { OnItemClick = handler };
    public static TemplatedGridViewElement<T> SelectedIndexChanged<T>(this TemplatedGridViewElement<T> el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static TemplatedGridViewElement<T> SelectionChanged<T>(this TemplatedGridViewElement<T> el, Action<IReadOnlyList<T>> handler) =>
        el with { OnSelectionChanged = handler };
    public static TemplatedListViewElement<T> ItemClick<T>(this TemplatedListViewElement<T> el, Action<T> handler) =>
        el with { OnItemClick = handler };
    public static TemplatedListViewElement<T> SelectedIndexChanged<T>(this TemplatedListViewElement<T> el, Action<int> handler) =>
        el with { OnSelectedIndexChanged = handler };
    public static TemplatedListViewElement<T> SelectionChanged<T>(this TemplatedListViewElement<T> el, Action<IReadOnlyList<T>> handler) =>
        el with { OnSelectionChanged = handler };
    public static TemplatedTreeViewElement<T> Expanding<T>(this TemplatedTreeViewElement<T> el, Action<T> handler) =>
        el with { OnExpanding = handler };
    public static TemplatedTreeViewElement<T> ItemInvoked<T>(this TemplatedTreeViewElement<T> el, Action<T> handler) =>
        el with { OnItemInvoked = handler };
    public static TitleBarElement LeftHeader(this TitleBarElement el, Element leftHeader) =>
        el with { LeftHeader = leftHeader };
    public static TitleBarElement RightHeader(this TitleBarElement el, Element rightHeader) =>
        el with { RightHeader = rightHeader };
    public static TreeViewElement Expanding(this TreeViewElement el, Action<TreeViewNodeData> handler) =>
        el with { OnExpanding = handler };
    public static TreeViewElement ItemInvoked(this TreeViewElement el, Action<TreeViewNodeData> handler) =>
        el with { OnItemInvoked = handler };
    public static ViewboxElement Stretch(this ViewboxElement el, Stretch stretch) =>
        el with { Stretch = stretch };
    public static ViewboxElement StretchDirection(this ViewboxElement el, StretchDirection direction) =>
        el with { StretchDirection = direction };
    public static VirtualListElement VisibleRangeChanged(this VirtualListElement el, Action<int, int> handler) =>
        el with { OnVisibleRangeChanged = handler };
    public static TitleBarElement WithNavigation<TRoute>(this TitleBarElement el, NavigationHandle<TRoute> nav)
        where TRoute : notnull => el with
        {
            IsBackButtonVisible = true, IsBackButtonEnabled = nav.CanGoBack, OnBackRequested = () => nav.GoBack()
        };

    public static NavigationViewElement WithNavigation<TRoute>(this NavigationViewElement el,
        NavigationHandle<TRoute> nav, Func<TRoute, string> routeToTag, Func<string, TRoute> tagToRoute,
        Func<TRoute>? settingsRoute = null) where TRoute : notnull =>
        el with
        {
            SelectedTag = routeToTag(nav.CurrentRoute),
            OnItemInvoked = tag =>
            {
                if (tag != null && tag != NavigationViewElement.SettingsTag) nav.Navigate(tagToRoute(tag));
            },
            OnSettingsSelected = settingsRoute == null ? el.OnSettingsSelected : () => nav.Navigate(settingsRoute()),
            OnBackRequested = () => nav.GoBack(), IsBackEnabled = nav.CanGoBack
        };
}
