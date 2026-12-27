using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Advanced.Win2D;
using Avaron.UI.Reactor.Charting;
using Avaron.UI.Reactor.Charting.D3;
using static Avaron.UI.Reactor.Factories;
using static Avaron.UI.Reactor.Charting.Charts;

namespace Compatibility;

internal static class ChartChecks
{
    public static async Task RunAsync(ReactorHost host)
    {
        var scale = new LinearScale([0, 10], [0, 100]);
        if (Math.Abs(scale.Map(2.5) - 25) > 0.0001 || Math.Abs(scale.Invert(75) - 7.5) > 0.0001)
            throw new Exception("LinearScale did not map and invert values correctly.");
        var line = LineGenerator.Create();
        var path = line.Generate([(0d, 0d), (1d, 1d), (2d, 0d)]);
        if (string.IsNullOrWhiteSpace(path) || !path.Contains('L'))
            throw new Exception("D3 line generation did not produce a path.");
        var pies = PieGenerator.Generate([1d, 2d, 3d], x => x, sort: false);
        if (pies.Length != 3 || pies.Sum(static a => a.Value) != 6)
            throw new Exception("D3 pie generation returned an invalid layout.");

        host.Mount(_ => (Element)LineChart(new[] { (X: 0d, Y: 1d), (X: 1d, Y: 3d) }, p => p.X, p => p.Y).Width(240).Height(160));
        await Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        if (host.Content is not Canvas chartCanvas || chartCanvas.Children.Count == 0)
            throw new Exception("LineChart did not create a WPF canvas with drawing children.");

        var invoked = 0;
        host.Mount(_ => (Element)LineChart(new[] { (X: 0d, Y: 1d), (X: 1d, Y: 3d) }, p => p.X, p => p.Y)
            .Interactive().OnPointInvoke((_, _) => invoked++).FocusColor(Colors.Red).SeriesNames("values"));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not Canvas interactiveCanvas || !interactiveCanvas.Focusable)
            throw new Exception("Interactive LineChart did not make its WPF canvas focusable.");
        var hit = interactiveCanvas.Children.OfType<System.Windows.Shapes.Ellipse>().LastOrDefault();
        if (hit is null) throw new Exception("Interactive LineChart did not create point hit targets.");
        hit.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
        {
            RoutedEvent = UIElement.MouseLeftButtonUpEvent
        });
        if (invoked == 0) throw new Exception("Interactive LineChart did not invoke its point callback.");

        host.Mount(_ => (Element)LineChart(new[] { (X: 0d, Y: 1d) }, p => p.X, p => p.Y)
            .AlternateView(TextBlock("table")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (host.Content is not Grid alternateGrid || alternateGrid.Children.Count != 2 || alternateGrid.Children[1].Visibility != Visibility.Collapsed)
            throw new Exception("Chart alternate view did not mount in the hidden state.");

        var draws = 0;
        host.Mount(_ => (Element)Win2DCanvas((session, args) =>
        {
            draws++;
            session.DrawLine(0, 0, 8, 8, Brushes.Black);
        }));
        await Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        if (host.Content is not CanvasControl canvas)
            throw new Exception("Win2DCanvas did not mount its WPF canvas control.");
        canvas.Invalidate();
        await Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        if (draws == 0)
            throw new Exception("Win2DCanvas did not invoke its DrawingContext callback.");
    }
}
