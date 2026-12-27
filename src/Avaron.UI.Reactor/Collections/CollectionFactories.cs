using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Reactor.Layout;

namespace Avaron.UI.Reactor;

/// <summary>Factories for preview.19 layout and collection elements.</summary>
public static partial class Factories
{
    private static Optional<int> ToOptionalSelectedIndex(int? selectedIndex) =>
        selectedIndex.HasValue ? Optional<int>.Of(selectedIndex.Value) : Optional<int>.Unset;

    public static WrapGridElement WrapGrid(params Element?[] children) =>
        new(KeepElements(children));

    public static WrapGridElement WrapGrid(int maxRowsOrColumns, params Element?[] children) =>
        new(KeepElements(children)) { MaximumRowsOrColumns = maxRowsOrColumns };

    public static ViewboxElement Viewbox(Element child) => new(child);

    public static CanvasElement Canvas(params Element?[] children) =>
        new(KeepElements(children));

    public static FlexElement Flex(params Element?[] children) =>
        new(KeepElements(children));

    public static FlexElement Flex(FlexDirection direction, params Element?[] children) =>
        new(KeepElements(children)) { Direction = direction };

    public static FlexElement FlexRow(params Element?[] children) =>
        new(KeepElements(children)) { Direction = FlexDirection.Row };

    public static FlexElement FlexColumn(params Element?[] children) =>
        new(KeepElements(children)) { Direction = FlexDirection.Column };

    public static ListViewElement ListView(params Element[] items) =>
        new(KeepElements(items));

    public static ListViewElement ListView(int selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = Optional<int>.Of(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static ListViewElement ListView(int? selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = ToOptionalSelectedIndex(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static ListViewElement ListView(Optional<int> selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = selectedIndex,
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static GridViewElement GridView(params Element[] items) =>
        new(KeepElements(items));

    public static GridViewElement GridView(int selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = Optional<int>.Of(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static GridViewElement GridView(int? selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = ToOptionalSelectedIndex(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static GridViewElement GridView(Optional<int> selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = selectedIndex,
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static FlipViewElement FlipView(params Element[] items) =>
        new(KeepElements(items));

    public static FlipViewElement FlipView(int selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = Optional<int>.Of(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static FlipViewElement FlipView(int? selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = ToOptionalSelectedIndex(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static FlipViewElement FlipView(Optional<int> selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params Element[] items) =>
        new(KeepElements(items))
        {
            SelectedIndex = selectedIndex,
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static PivotElement Pivot(params PivotItemData[] items) => new(items);

    public static PivotElement Pivot(int selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params PivotItemData[] items) =>
        new(items)
        {
            SelectedIndex = Optional<int>.Of(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static PivotElement Pivot(int? selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params PivotItemData[] items) =>
        new(items)
        {
            SelectedIndex = ToOptionalSelectedIndex(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static PivotElement Pivot(Optional<int> selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params PivotItemData[] items) =>
        new(items)
        {
            SelectedIndex = selectedIndex,
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static PivotItemData PivotItem(string header, Element content) =>
        new(header, content);

    public static TemplatedListViewElement<T> ListView<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder) =>
        new(items, keySelector, viewBuilder);

    public static TemplatedListViewElement<T> ListView<T>(
        IReadOnlyList<T> items,
        Func<T, int, Element> viewBuilder) where T : IReactorKeyed =>
        new(items, static item => item.Key, viewBuilder);

    public static TemplatedGridViewElement<T> GridView<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder) =>
        new(items, keySelector, viewBuilder);

    public static TemplatedGridViewElement<T> GridView<T>(
        IReadOnlyList<T> items,
        Func<T, int, Element> viewBuilder) where T : IReactorKeyed =>
        new(items, static item => item.Key, viewBuilder);

    public static TemplatedFlipViewElement<T> FlipView<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder) =>
        new(items, keySelector, viewBuilder);

    public static TemplatedFlipViewElement<T> FlipView<T>(
        IReadOnlyList<T> items,
        Func<T, int, Element> viewBuilder) where T : IReactorKeyed =>
        new(items, static item => item.Key, viewBuilder);

    public static LazyVStackElement<T> LazyVStack<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder) =>
        new(items, keySelector, viewBuilder);

    public static LazyVStackElement<T> LazyVStack<T>(
        IReadOnlyList<T> items,
        Func<T, int, Element> viewBuilder) where T : IReactorKeyed =>
        new(items, static item => item.Key, viewBuilder);

    public static LazyHStackElement<T> LazyHStack<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder) =>
        new(items, keySelector, viewBuilder);

    public static LazyHStackElement<T> LazyHStack<T>(
        IReadOnlyList<T> items,
        Func<T, int, Element> viewBuilder) where T : IReactorKeyed =>
        new(items, static item => item.Key, viewBuilder);

    public static ItemsRepeaterElement<T> ItemsRepeater<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder) =>
        new(items, keySelector, viewBuilder);

    public static ItemsRepeaterElement<T> ItemsRepeater<T>(
        IReadOnlyList<T> items,
        Func<T, int, Element> viewBuilder) where T : IReactorKeyed =>
        new(items, static item => item.Key, viewBuilder);

    public static ItemsViewElement<T> ItemsView<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, int, Element> viewBuilder) =>
        new(items, keySelector, viewBuilder);

    public static ItemContainerElement ItemContainer(Element? child) => new(child);

    public static TreeViewElement TreeView(params TreeViewNodeData[] nodes) => new(nodes);

    public static TreeViewNodeData TreeNode(string content, params TreeViewNodeData[] children) =>
        new(content, children.Length == 0 ? null : children);

    public static TemplatedTreeViewElement<T> TreeView<T>(
        IReadOnlyList<T> items,
        Func<T, string> keySelector,
        Func<T, IReadOnlyList<T>?> childrenSelector,
        Func<T, Element> viewBuilder) =>
        new(items, keySelector, childrenSelector, viewBuilder);

    public static TemplatedTreeViewElement<T> TreeView<T>(
        IReadOnlyList<T> items,
        Func<T, IReadOnlyList<T>?> childrenSelector,
        Func<T, Element> viewBuilder) where T : IReactorKeyed =>
        new(items, static item => item.Key, childrenSelector, viewBuilder);

    public static MenuBarElement MenuBar(params MenuBarItemData[] items) => new(items);

    public static MenuBarItemData Menu(string title, params MenuFlyoutItemBase[] items) =>
        new(title, items);

    public static MenuFlyoutItemData MenuItem(string text, Action? onClick = null, string? icon = null) =>
        new(text, onClick, icon);

    public static ToggleMenuFlyoutItemData ToggleMenuItem(
        string text, bool isChecked = false, Action<bool>? onIsCheckedChanged = null, string? icon = null) =>
        new(text, isChecked, onIsCheckedChanged, icon);

    public static RadioMenuFlyoutItemData RadioMenuItem(
        string text, string groupName, bool isChecked = false, Action? onClick = null, string? icon = null) =>
        new(text, groupName, isChecked, onClick, icon);

    public static MenuFlyoutSeparatorData MenuSeparator() => new();

    public static MenuFlyoutSubItemData MenuSubItem(string text, params MenuFlyoutItemBase[] items) =>
        new(text, items);

    public static MenuFlyoutElement MenuFlyout(Element target, params MenuFlyoutItemBase[] items) =>
        new(target, items);

    public static MenuFlyoutContentElement MenuItems(params MenuFlyoutItemBase[] items) =>
        new(items);

    public static TabViewElement TabView(params TabViewItemData[] tabs) => new(tabs);

    public static TabViewElement TabView(int selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params TabViewItemData[] tabs) =>
        new(tabs)
        {
            SelectedIndex = Optional<int>.Of(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static TabViewElement TabView(int? selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params TabViewItemData[] tabs) =>
        new(tabs)
        {
            SelectedIndex = ToOptionalSelectedIndex(selectedIndex),
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static TabViewElement TabView(Optional<int> selectedIndex,
        Action<int>? onSelectedIndexChanged = null, params TabViewItemData[] tabs) =>
        new(tabs)
        {
            SelectedIndex = selectedIndex,
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static TabViewItemData Tab(string header, Element content) => new(header, content);
}
