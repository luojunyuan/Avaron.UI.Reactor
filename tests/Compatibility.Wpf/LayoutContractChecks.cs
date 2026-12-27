using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Layout;

namespace Compatibility;

/// <summary>WPF contracts for the core composition and layout elements.</summary>
internal static class LayoutContractChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        CheckRecordShapes();
        await CheckStackAndGroup(host);
        CheckCanvasAndFlex(host);
        CheckRelativePanelAndWrapGrid(host);
        CheckGrid(host);
    }

    private static void CheckRecordShapes()
    {
        var children = new Element[] { TextBlock("child") };

        var group = new GroupElement(children);
        group.Deconstruct(out var groupChildren);
        var canvas = new CanvasElement(children);
        canvas.Deconstruct(out var canvasChildren);
        var flex = new FlexElement(children);
        flex.Deconstruct(out var flexChildren);
        var relative = new RelativePanelElement(children);
        relative.Deconstruct(out var relativeChildren);
        var wrap = new WrapGridElement(children);
        wrap.Deconstruct(out var wrapChildren);
        var stack = new StackElement(Orientation.Horizontal, children, 3);
        stack.Deconstruct(out var stackOrientation, out var stackChildren);
        var grid = new GridElement(new GridDefinition([GridSize.Star()], [GridSize.Auto]), children);
        grid.Deconstruct(out var definition, out var gridChildren);

        if (groupChildren.Length != 1 || canvasChildren.Length != 1 || flexChildren.Length != 1 ||
            relativeChildren.Length != 1 || wrapChildren.Length != 1 || stackChildren.Length != 1 ||
            stackOrientation != Orientation.Horizontal || definition.Columns.Length != 1 ||
            gridChildren.Length != 1)
            throw new Exception("Layout record constructors or deconstructors lost their child arrays.");
    }

    private static async Task CheckStackAndGroup(ReactorHost host)
    {
        host.Mount(_ => VStack(4, TextBlock("one"), TextBlock("two")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not StackPanel stack || stack.Orientation != Orientation.Vertical || stack.Children.Count != 2)
            throw new Exception("VStack did not coordinate a native StackPanel.");
        if (stack.Children[0] is not FrameworkElement first || first.Margin.Bottom != 4)
            throw new Exception("Stack spacing was not applied to the WPF child margin.");

        host.Mount(_ => Group(TextBlock("a"), TextBlock("b")));
        if (host.Content is not StackPanel group || group.Children.Count != 2)
            throw new Exception("Group did not reconcile its WPF children.");
    }

    private static void CheckCanvasAndFlex(ReactorHost host)
    {
        host.Mount(_ => Canvas(TextBlock("canvas").CanvasPosition(12, 8)) with
        {
            Width = 80,
            Height = 40,
            Background = Brushes.AliceBlue,
        });
        if (host.Content is not System.Windows.Controls.Canvas canvas || canvas.Children.Count != 1 ||
            System.Windows.Controls.Canvas.GetLeft(canvas.Children[0]) != 12 ||
            System.Windows.Controls.Canvas.GetTop(canvas.Children[0]) != 8 ||
            canvas.Width != 80 || canvas.Height != 40 || canvas.Background != Brushes.AliceBlue)
            throw new Exception("Canvas properties or attached child coordinates were not updated.");

        host.Mount(_ => FlexRow(TextBlock("grow").Flex(grow: 2), TextBlock("fixed")));
        if (host.Content is not FlexPanel flex || flex.Direction != FlexDirection.Row || flex.Children.Count != 2 ||
            Math.Abs(FlexPanel.GetGrow(flex.Children[0]) - 2) > 0.001)
            throw new Exception("FlexElement did not transfer its direction and child Yoga properties.");

        host.Mount(_ => FlexColumn(TextBlock("column")));
        if (host.Content is not FlexPanel updated || updated.Direction != FlexDirection.Column)
            throw new Exception("FlexElement did not update its native direction.");
    }

    private static void CheckRelativePanelAndWrapGrid(ReactorHost host)
    {
        host.Mount(_ => RelativePanel(
            TextBlock("left").RelativePanel("left", alignLeftWithPanel: true, alignTopWithPanel: true),
            TextBlock("right").RelativePanel("right", rightOf: "left")));
        if (host.Content is not RelativePanel relative || relative.Children.Count != 2 ||
            double.IsNaN(System.Windows.Controls.Canvas.GetLeft(relative.Children[1])))
            throw new Exception("RelativePanel did not resolve sibling constraints on WPF.");

        host.Mount(_ => WrapGrid(2, TextBlock("a"), TextBlock("b")) with
        {
            Orientation = Orientation.Vertical,
            ItemWidth = 24,
            ItemHeight = 16,
        });
        if (host.Content is not WrapPanel wrap ||
            wrap.Orientation != Orientation.Vertical || wrap.ItemWidth != 24 || wrap.ItemHeight != 16 ||
            wrap.Children.Count != 2)
            throw new Exception("WrapGrid did not coordinate its WPF panel properties.");
    }

    private static void CheckGrid(ReactorHost host)
    {
        var grid = Factories.Grid(
            [GridSize.Px(40), GridSize.Star()],
            [GridSize.Auto, GridSize.Star()],
            TextBlock("cell").Grid(row: 1, column: 1));
        host.Mount(_ => grid);
        if (host.Content is not System.Windows.Controls.Grid native ||
            native.ColumnDefinitions.Count != 2 || native.RowDefinitions.Count != 2 ||
            native.Children.Count != 1 || System.Windows.Controls.Grid.GetRow(native.Children[0]) != 1 ||
            System.Windows.Controls.Grid.GetColumn(native.Children[0]) != 1)
            throw new Exception("Grid did not coordinate tracks and attached child placement.");

        host.Mount(_ => grid with { ColumnSpacing = 5, RowSpacing = 7 });
        if (host.Content is not System.Windows.Controls.Grid spaced ||
            spaced.ColumnDefinitions.Count != 3 || spaced.RowDefinitions.Count != 3 ||
            System.Windows.Controls.Grid.GetColumn(spaced.Children[0]) != 2 ||
            System.Windows.Controls.Grid.GetRow(spaced.Children[0]) != 2)
            throw new Exception("Grid spacing did not rebuild WPF gap tracks and child spans.");
    }
}
