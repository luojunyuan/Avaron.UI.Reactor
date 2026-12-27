using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Avaron.UI.Reactor.Controls;
using Avaron.UI.Reactor.Data;
using Avaron.UI.Reactor.Data.Providers;

namespace Compatibility;

/// <summary>
/// Native WPF checks for the preview.19 collection descriptors.  The checks
/// intentionally drive controls through ReactorHost so child reconciliation,
/// selection callbacks and unmount cleanup are covered together.
/// </summary>
internal static class CollectionChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        CheckLayoutControls(host);
        await CheckListSelectionAndUpdate(host);
        CheckPivotAndTree(host);
        CheckMenuCleanup(host);
        await CheckNavigationControls(host);
        CheckAdditionalLayouts(host);
        await CheckDataGrid(host);
    }

    private static void CheckLayoutControls(ReactorHost host)
    {
        host.Mount(_ => FlexRow(TextBlock("a"), TextBlock("b")));
        if (host.Content is not Avaron.UI.Reactor.Layout.FlexPanel flex || flex.Children.Count != 2)
            throw new Exception("FlexRow did not create a native FlexPanel with children.");

        host.Mount(_ => WrapGrid(2, TextBlock("a"), TextBlock("b")));
        if (host.Content is not WrapPanel wrap || wrap.Children.Count != 2)
            throw new Exception("WrapGrid did not reconcile native children.");

        host.Mount(_ => Viewbox(TextBlock("view")));
        if (host.Content is not Viewbox { Child: TextBlock { Text: "view" } })
            throw new Exception("Viewbox did not attach its child.");

        host.Mount(_ => Canvas(TextBlock("canvas").CanvasPosition(12, 8)));
        if (host.Content is not System.Windows.Controls.Canvas canvas || canvas.Children.Count != 1 ||
            System.Windows.Controls.Canvas.GetLeft(canvas.Children[0]) != 12 ||
            System.Windows.Controls.Canvas.GetTop(canvas.Children[0]) != 8)
            throw new Exception("Canvas child coordinates were not applied.");
    }

    private static async Task CheckListSelectionAndUpdate(ReactorHost host)
    {
        var selected = new List<int>();
        var state = new ListCase(selected);
        host.Mount(state);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not ListView list || list.Items.Count != 2 || list.SelectedIndex != 0)
            throw new Exception("ListView did not mount its items or controlled selection.");

        list.SelectedIndex = 1;
        if (selected.Count != 1 || selected[0] != 1)
            throw new Exception($"ListView selection callback did not receive the selected index (count={selected.Count}, values={string.Join(',', selected)}).");

        var first = list.Items[0];
        state.Replace();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not ListView updated || updated.Items.Count != 1 || updated.SelectedIndex != 0)
            throw new Exception("ListView dynamic item update failed.");

        host.Mount(_ => TextBlock("unmounted"));
        if (first is FrameworkElement child && child.Parent is not null)
            throw new Exception("Removed ListView child remained parented after unmount.");
    }

    private static void CheckPivotAndTree(ReactorHost host)
    {
        host.Mount(_ => Pivot(1, null,
            PivotItem("First", TextBlock("first")),
            PivotItem("Second", TextBlock("second"))));
        if (host.Content is not TabControl pivot || pivot.Items.Count != 2 || pivot.SelectedIndex != 1)
            throw new Exception("Pivot did not create a native TabControl with selected content.");

        host.Mount(_ => TreeView(TreeNode("Root", TreeNode("Child"))));
        if (host.Content is not System.Windows.Controls.TreeView tree || tree.Items.Count != 1)
            throw new Exception("TreeView did not mount its root node.");
        if (tree.Items[0] is not TreeViewItem root || root.Items.Count != 1)
            throw new Exception("TreeView did not reconcile nested nodes.");
    }

    private static void CheckMenuCleanup(ReactorHost host)
    {
        var clicks = 0;
        host.Mount(_ => MenuBar(Menu("File", MenuItem("Open", () => clicks++))));
        if (host.Content is not System.Windows.Controls.Menu menu || menu.Items.Count != 1)
            throw new Exception("MenuBar did not mount a native Menu.");
        if (menu.Items[0] is not System.Windows.Controls.MenuItem file || file.Items.Count != 1)
            throw new Exception("MenuBar did not mount nested menu items.");
        ((System.Windows.Controls.MenuItem)file.Items[0]).RaiseEvent(
            new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        if (clicks != 1)
            throw new Exception("Menu item callback was not invoked.");

        host.Mount(_ => TextBlock("after-menu"));
        if (menu.Parent is not null)
            throw new Exception("Menu remained parented after replacement.");
    }

    private static async Task CheckNavigationControls(ReactorHost host)
    {
        var selectedTags = new List<string?>();
        var invokedTags = new List<string?>();
        var paneStates = new List<bool>();
        var backRequests = 0;
        host.Mount(_ => NavigationView(
                [NavItem("Home", tag: "home"), NavItem("Settings", tag: "settings")],
                TextBlock("navigation-content"))
            .SelectedTagChanged(selectedTags.Add)
            .ItemInvoked(invokedTags.Add)
            .PaneOpenChanged(paneStates.Add)
            .BackRequested(() => backRequests++) with
        {
            SelectedTag = "home",
            IsBackEnabled = true,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Visible,
        });

        if (host.Content is not NavigationView navigation ||
            navigation.Children.OfType<NavigationViewItem>().Count() < 2 ||
            navigation.SelectedTag != "home")
            throw new Exception("NavigationView did not mount its native pane and selected item.");

        var home = navigation.Children.OfType<NavigationViewItem>().First(item => item.Data?.Tag == "home");
        home.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (invokedTags.Count != 1 || invokedTags[0] != "home")
            throw new Exception("NavigationView item invocation callback did not fire.");

        navigation.TogglePane();
        if (paneStates.Count != 1 || paneStates[0])
            throw new Exception("NavigationView pane toggle did not update state.");

        var menuButton = navigation.Children.OfType<System.Windows.Controls.Button>().First(button => Equals(button.Content, "Menu"));
        menuButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (paneStates.Count != 2 || !paneStates[1])
            throw new Exception("NavigationView menu button did not reopen the pane.");

        host.Mount(_ => BreadcrumbBar(
            [Breadcrumb("Home", "root"), Breadcrumb("Details", "details")],
            item => selectedTags.Add(item.Tag as string)));
        if (host.Content is not BreadcrumbBar breadcrumbs || breadcrumbs.Children.Count != 2)
            throw new Exception("BreadcrumbBar did not create one button per item.");
        ((Button)breadcrumbs.Children[1]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (selectedTags.LastOrDefault() != "details")
            throw new Exception("BreadcrumbBar item callback did not receive the clicked item.");

        var selectorChanges = new List<int>();
        host.Mount(_ => SelectorBar(
            [SelectorBarItem("One"), SelectorBarItem("Two")], Optional<int>.Of(0), selectorChanges.Add));
        if (host.Content is not SelectorBar selector || selector.Items.Count != 2 || selector.SelectedIndex != 0)
            throw new Exception("SelectorBar did not mount its items or controlled selection.");
        selector.SelectedIndex = 1;
        if (selectorChanges.Count != 1 || selectorChanges[0] != 1)
            throw new Exception("SelectorBar selection callback did not fire.");

        var pageChanges = new List<int>();
        host.Mount(_ => PipsPager(3, Optional<int>.Of(0), pageChanges.Add)
            .PreviousButtonVisibility(PipsPagerButtonVisibility.Visible)
            .NextButtonVisibility(PipsPagerButtonVisibility.Visible));
        if (host.Content is not PipsPager pager || pager.NumberOfPages != 3 || pager.SelectedPageIndex != 0)
            throw new Exception("PipsPager did not mount its pages or controlled index.");
        var pageTwo = pager.Children.OfType<System.Windows.Controls.Button>().First(button => Equals(button.Tag, 1));
        pageTwo.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (pageChanges.Count != 1 || pageChanges[0] != 1 || pager.SelectedPageIndex != 1)
            throw new Exception("PipsPager page button did not update selection.");

        var splitChanges = new List<bool>();
        host.Mount(_ => SplitView(TextBlock("pane"), TextBlock("content"))
            .IsPaneOpen(true, splitChanges.Add));
        if (host.Content is not SplitView split || split.Children.Count != 2 || split.ColumnDefinitions.Count != 2)
            throw new Exception("SplitView did not mount pane and content columns.");
        split.TogglePane();
        if (splitChanges.Count != 1 || splitChanges[0])
            throw new Exception("SplitView pane callback did not report the closed state.");

        var navigated = 0;
        host.Mount(_ => Frame(typeof(NavigationCheckPage)).Navigated(_ => navigated++));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not System.Windows.Controls.Frame frame || frame.Content is not NavigationCheckPage || navigated == 0)
            throw new Exception("Frame did not navigate to its source page.");

        var titleBack = 0;
        host.Mount(_ => TitleBar("App").BackButtonVisible(true).BackButtonEnabled(true).BackRequested(() => titleBack++));
        if (host.Content is not TitleBar titleBar || titleBar.Children.OfType<System.Windows.Controls.Button>().FirstOrDefault() is not { } back)
            throw new Exception("TitleBar did not mount its navigation button.");
        back.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (titleBack != 1)
            throw new Exception("TitleBar back callback did not fire.");
    }

    private static void CheckAdditionalLayouts(ReactorHost host)
    {
        host.Mount(_ => RelativePanel(
            TextBlock("one").RelativePanel("one", alignLeftWithPanel: true, alignTopWithPanel: true),
            TextBlock("two").RelativePanel("two", rightOf: "one")));
        if (host.Content is not RelativePanel relative || relative.Children.Count != 2)
            throw new Exception("RelativePanel did not mount its constrained children.");
        if (double.IsNaN(System.Windows.Controls.Canvas.GetLeft(relative.Children[1])))
            throw new Exception("RelativePanel did not resolve sibling placement.");

        host.Mount(_ => ParallaxView(TextBlock("parallax"), verticalShift: 20));
        if (host.Content is not ParallaxView { Child: TextBlock { Text: "parallax" } })
            throw new Exception("ParallaxView did not attach its child.");

        host.Mount(_ => SemanticZoom(TextBlock("in"), TextBlock("out")));
        if (host.Content is not SemanticZoom zoom || zoom.Children.Count != 2 ||
            zoom.Children[0].Visibility != Visibility.Visible || zoom.Children[1].Visibility != Visibility.Collapsed)
            throw new Exception("SemanticZoom did not show its zoomed-in view.");
        zoom.ToggleView();
        if (zoom.Children[0].Visibility != Visibility.Collapsed || zoom.Children[1].Visibility != Visibility.Visible)
            throw new Exception("SemanticZoom did not switch views.");

        var refreshes = 0;
        host.Mount(_ => RefreshContainer(TextBlock("refresh"), () => refreshes++));
        if (host.Content is not RefreshContainer refresh)
            throw new Exception("RefreshContainer did not mount.");
        refresh.RequestRefresh();
        if (refreshes != 1)
            throw new Exception("RefreshContainer callback did not fire.");

        var swipes = 0;
        host.Mount(_ => SwipeControl(TextBlock("swipe"), [SwipeItem("Delete", () => swipes++)]));
        if (host.Content is not SwipeControl swipe || swipe.Children.Count < 2)
            throw new Exception("SwipeControl did not create its action surface.");
        swipe.RevealLeft();
        var action = swipe.Children.OfType<StackPanel>().SelectMany(panel => panel.Children.OfType<System.Windows.Controls.Button>()).FirstOrDefault();
        action?.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (swipes != 1)
            throw new Exception("SwipeControl action callback did not fire.");
    }

    private static async Task CheckDataGrid(ReactorHost host)
    {
        var rows = new[]
        {
            new GridRow(1, "Alpha", 8),
            new GridRow(2, "Beta", 3),
            new GridRow(3, "Gamma", 9),
        };
        var source = new ListDataSource<GridRow>(rows, row => row.Id);
        var auto = Factories.AutoColumns<GridRow>();
        if (auto.Count != 3 || auto[0].Name != nameof(GridRow.Id) || auto[1].Name != nameof(GridRow.Name))
            throw new Exception("DataGrid AutoColumns did not preserve reflected property order.");

        var custom = Factories.Column<GridRow>(nameof(GridRow.Name), row => row.Name)
            .Width(180).NotSortable().Build();
        if (custom.Width != 180 || custom.Sortable || custom.Name != nameof(GridRow.Name))
            throw new Exception("DataGrid Column builder did not retain width and sortable metadata.");

        IReadOnlySet<RowKey>? selected = null;
        host.Mount(_ => Factories.DataGrid(
            source,
            auto,
            selectionMode: Avaron.UI.Reactor.Controls.SelectionMode.Multiple,
            onSelectionChanged: keys => selected = new HashSet<RowKey>(keys)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not System.Windows.Controls.DataGrid grid ||
            grid.Columns.Count != 3 || grid.Items.Count != 3)
            throw new Exception("DataGrid did not mount native columns and rows.");

        grid.SelectedItems.Add(grid.Items[1]);
        if (selected is null || !selected.Contains(new RowKey("2")))
            throw new Exception("DataGrid multi-selection did not report the selected row key.");

        // WPF's collection view supplies the native sort path used by the
        // DataGrid header.  Verify the descriptor's sort member is wired to
        // the source property and that a descending view reorders rows.
        if (grid.Columns[2].SortMemberPath != nameof(GridRow.Score))
            throw new Exception("DataGrid column did not expose its sort member path.");
        grid.Items.SortDescriptions.Add(new System.ComponentModel.SortDescription(
            nameof(GridRow.Score), System.ComponentModel.ListSortDirection.Descending));
        if (grid.Items[0] is not GridRow { Score: 9 })
            throw new Exception("DataGrid native sorting did not reorder rows.");
    }

    private sealed record GridRow(int Id, string Name, int Score);

    private sealed class NavigationCheckPage : Page
    {
    }

    private sealed class ListCase(List<int> selected) : Component
    {
        private Action<bool>? _setReplacement;

        public override Element Render()
        {
            var (replacement, setReplacement) = UseState(false);
            _setReplacement = setReplacement;
            var items = replacement
                ? new[] { TextBlock("replacement").WithKey("replacement") }
                : new[] { TextBlock("one").WithKey("one"), TextBlock("two").WithKey("two") };
            return ListView(Optional<int>.Of(replacement ? 0 : 0), selected.Add, items);
        }

        public void Replace() => _setReplacement?.Invoke(true);
    }
}
