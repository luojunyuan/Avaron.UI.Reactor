namespace Avaron.UI.Reactor;

/// <summary>Fluent collection and navigation modifiers matching preview.19.</summary>
public static partial class ElementExtensions
{
    public static ListViewElement SelectionMode(this ListViewElement element, ListViewSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static GridViewElement SelectionMode(this GridViewElement element, ListViewSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static TreeViewElement SelectionMode(this TreeViewElement element, TreeViewSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static TemplatedListViewElement<T> SelectionMode<T>(
        this TemplatedListViewElement<T> element, ListViewSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static TemplatedGridViewElement<T> SelectionMode<T>(
        this TemplatedGridViewElement<T> element, ListViewSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static ItemsViewElement<T> SelectionMode<T>(
        this ItemsViewElement<T> element, ItemsViewSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static ListViewElement ItemContainerStyle(this ListViewElement element, System.Windows.Style style) =>
        element with { ItemContainerStyle = style };

    public static GridViewElement ItemContainerStyle(this GridViewElement element, System.Windows.Style style) =>
        element with { ItemContainerStyle = style };

    public static ListViewElement IncrementalLoadingTrigger(
        this ListViewElement element, IncrementalLoadingTrigger trigger) =>
        element with { IncrementalLoadingTrigger = trigger };

    public static GridViewElement IncrementalLoadingTrigger(
        this GridViewElement element, IncrementalLoadingTrigger trigger) =>
        element with { IncrementalLoadingTrigger = trigger };

    public static TabViewElement IsAddTabButtonVisible(this TabViewElement element, bool visible = true) =>
        element with { IsAddTabButtonVisible = visible };

    public static TabViewElement TabWidthMode(this TabViewElement element, TabViewWidthMode mode) =>
        element with { TabWidthMode = mode };

    public static TabViewElement CloseButtonOverlayMode(
        this TabViewElement element, TabViewCloseButtonOverlayMode mode) =>
        element with { CloseButtonOverlayMode = mode };

    public static TabViewElement CanDragTabs(this TabViewElement element, bool canDrag = true) =>
        element with { CanDragTabs = canDrag };

    public static TabViewElement CanReorderTabs(this TabViewElement element, bool canReorder = true) =>
        element with { CanReorderTabs = canReorder };

    public static TabViewElement AllowDropTabs(this TabViewElement element, bool allow = true) =>
        element with { AllowDropTabs = allow };

    public static TabViewElement TabStripHeader(this TabViewElement element, Element header) =>
        element with { TabStripHeader = header };

    public static TabViewElement TabStripFooter(this TabViewElement element, Element footer) =>
        element with { TabStripFooter = footer };
}
