using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Charting;
using Avaron.UI.Reactor.Charting.D3;
using static Avaron.UI.Reactor.Charting.Charts;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

/// <summary>Runtime checks for chart reconciliation and WPF element ownership.</summary>
internal static class ChartRuntimeChecks
{
    public static async Task RunAsync(ReactorHost host)
    {
        await CheckLineRedrawAndRemoval(host);
        await CheckPieTreeAndForce(host);
    }

    private static async Task CheckLineRedrawAndRemoval(ReactorHost host)
    {
        var data = new List<(double X, double Y)> { (0, 1), (1, 3) };
        var ready = 0;
        Action rerender = null!;
        var showChart = true;
        var version = 0;
        var chart = LineChart(data, p => p.X, p => p.Y)
            .Width(240)
            .Height(160)
            .OnReady(_ => ready++);

        host.Mount(ctx =>
        {
            var (_, setVersion) = ctx.UseState(0);
            rerender = () => setVersion(++version);
            return showChart ? (Element)chart : LineChart(Array.Empty<(double X, double Y)>(), p => p.X, p => p.Y).Width(240).Height(160);
        });
        await Settle();
        if (host.Content is not Canvas canvas || canvas.Children.Count == 0)
            throw new Exception("A line chart did not mount drawing children.");
        var firstCanvas = canvas;
        var firstCount = canvas.Children.Count;
        var firstPath = canvas.Children.OfType<System.Windows.Shapes.Path>().FirstOrDefault()?.Data?.ToString();

        data.Add((2, 2));
        rerender();
        await Settle();
        var secondPath = canvas.Children.OfType<System.Windows.Shapes.Path>().FirstOrDefault()?.Data?.ToString();
        if (!ReferenceEquals(firstCanvas, host.Content) || firstPath == secondPath || ready < 2)
            throw new Exception($"A chart redraw did not retain its canvas, update its path, and invoke OnReady (same={ReferenceEquals(firstCanvas, host.Content)}, pathChanged={firstPath != secondPath}, count={canvas.Children.Count}/{firstCount}, ready={ready}).");

        showChart = false;
        rerender();
        await Settle();
        if (host.Content is not Canvas emptyCanvas || emptyCanvas.Children.Count != 0)
            throw new Exception("Replacing a chart with empty data left stale drawing children.");
    }

    private static async Task CheckPieTreeAndForce(ReactorHost host)
    {
        var pieReady = 0;
        host.Mount(_ => (Element)PieChart(new[] { 1d, 2d, double.NaN }, value => value)
            .Width(220)
            .Height(180)
            .InnerRadius(20)
            .OnReady(_ => pieReady++));
        await Settle();
        if (host.Content is not Canvas pie || pie.Children.OfType<System.Windows.Shapes.Path>().Count() != 3 || pieReady != 1)
            throw new Exception("Pie chart did not render all slices or invoke OnReady once.");

        var treeReady = 0;
        host.Mount(_ => (Element)TreeChart("root", value => value == "root" ? new[] { "left", "right" } : null, value => value)
            .Width(260)
            .Height(180)
            .OnReady(_ => treeReady++));
        await Settle();
        if (host.Content is not Canvas tree || tree.Children.OfType<System.Windows.Shapes.Ellipse>().Count() != 3 || treeReady != 1)
            throw new Exception("Tree chart did not render its hierarchy.");

        ForceGraphHandle? forceHandle = null;
        var nodes = new[] { new ForceNode { Label = "a" }, new ForceNode { Label = "b" } };
        host.Mount(_ => (Element)ForceGraph(nodes, [new ForceLink(0, 1), new ForceLink(-1, 1)])
            .Width(260)
            .Height(180)
            .Iterations(4)
            .OnReady(handle => forceHandle = handle));
        await Settle();
        if (forceHandle is null || forceHandle.NodeEllipses.Length != 2 || forceHandle.LinkLines.Length != 1)
            throw new Exception("Force graph did not filter invalid links or expose live handles.");
        var xBefore = forceHandle.LinkLines[0].X1;
        forceHandle.Simulation.Tick();
        forceHandle.SyncPositions();
        if (forceHandle.LinkLines[0].X1 == xBefore && forceHandle.LinkLines[0].Y1 == forceHandle.LinkLines[0].Y2)
            throw new Exception("Force graph SyncPositions did not update its link geometry.");

        host.Mount(_ => (Element)ForceGraph(Array.Empty<ForceNode>(), Array.Empty<ForceLink>()).Width(260).Height(180));
        await Settle();
        if (host.Content is not Canvas forceCanvas || forceCanvas.Children.Count != 0)
            throw new Exception("Removing all force graph nodes left stale WPF children.");
    }

    private static async Task Settle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
}
