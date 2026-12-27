using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Avaron.UI.Reactor.Charting.D3;
using static Avaron.UI.Reactor.Charting.D3Charts;

namespace Avaron.UI.Reactor.Charting;

public sealed class TreeChartElement<T>
{
    internal T Root { get; init; } = default!;
    internal Func<T, IEnumerable<T>?> ChildrenAccessor { get; init; } = _ => null;
    internal Func<T, string>? LabelAccessor { get; init; }
    private double _width = 600, _height = 400, _radius = 6;
    private string _linkColor = "#999999", _nodeColor = "#4285f4"; private string? _title, _description; private Element? _alternateView; private Action<TreeChartHandle>? _onReady;
    public TreeChartElement<T> Width(double value) { _width = value; return this; }
    public TreeChartElement<T> Height(double value) { _height = value; return this; }
    public TreeChartElement<T> LinkColor(string value) { _linkColor = value; return this; }
    public TreeChartElement<T> NodeColor(string value) { _nodeColor = value; return this; }
    public TreeChartElement<T> NodeRadius(double value) { _radius = value; return this; }
    public TreeChartElement<T> Title(string value) { _title = value; return this; }
    public TreeChartElement<T> Description(string value) { _description = value; return this; }
    public TreeChartElement<T> AlternateView(Element view) { _alternateView = view ?? throw new ArgumentNullException(nameof(view)); return this; }
    public TreeChartElement<T> OnReady(Action<TreeChartHandle> callback) { _onReady = callback ?? throw new ArgumentNullException(nameof(callback)); return this; }
    public Element ToElement()
    {
        ChartingRuntime.Activate();
        var layout = TreeLayout.Create<T>().Size(Math.Max(0, _width - 40), Math.Max(0, _height - 40)); var root = layout.Hierarchy(Root, ChildrenAccessor); layout.Layout(root);
        var nodes = root.Descendants().ToArray(); var link = Brush(_linkColor); var nodeBrush = Brush(_nodeColor); var children = new List<Element>();
        foreach (var node in nodes) foreach (var child in node.Children) children.Add(D3Link(node.X + 20, node.Y + 20, child.X + 20, child.Y + 20, link));
        foreach (var node in nodes) { children.Add(D3Circle(node.X + 20, node.Y + 20, _radius) with { Fill = nodeBrush, Stroke = Brushes.White, StrokeThickness = 1 }); if (LabelAccessor is not null) children.Add(Text(node.X + 20 + _radius + 3, node.Y + 15, LabelAccessor(node.Data), 10, ChartForeground)); }
        if (_title is not null) children.Add(Text(8, 4, _title, 14, ChartForeground));
        var canvas = D3Canvas(_width, _height, [.. children]);
        if (_title is not null) canvas = canvas.AutomationName(_title);
        if (_description is not null) canvas = canvas.HelpText(_description);
        if (_onReady is not null) canvas = canvas.ConfigureNative(c => _onReady(new TreeChartHandle((Canvas)c)));
        var result = (Element)canvas;
        return _alternateView is null ? result : Charts.WrapAlternateView(result, _alternateView);
    }
    public static implicit operator Element(TreeChartElement<T> chart) => chart.ToElement();
}
public sealed class TreeChartHandle { internal TreeChartHandle(Canvas canvas) { Canvas = canvas; } public Canvas Canvas { get; } }

public sealed class ForceGraphElement
{
    internal IReadOnlyList<ForceNode> InputNodes { get; init; } = [];
    internal IReadOnlyList<ForceLink> InputLinks { get; init; } = [];
    private double _width = 600, _height = 400, _charge = -100, _distance = 60; private int _iterations = 300; private string _linkColor = "#cccccc", _nodeColor = "#4285f4"; private string? _title, _description; private Element? _alternateView; private Action<ForceGraphHandle>? _onReady;
    public ForceGraphElement Width(double value) { _width = value; return this; } public ForceGraphElement Height(double value) { _height = value; return this; }
    public ForceGraphElement LinkColor(string value) { _linkColor = value; return this; } public ForceGraphElement NodeColor(string value) { _nodeColor = value; return this; }
    public ForceGraphElement Charge(double value) { _charge = value; return this; } public ForceGraphElement Distance(double value) { _distance = value; return this; } public ForceGraphElement Iterations(int value) { _iterations = value; return this; }
    public ForceGraphElement Title(string value) { _title = value; return this; } public ForceGraphElement Description(string value) { _description = value; return this; } public ForceGraphElement AlternateView(Element view) { _alternateView = view ?? throw new ArgumentNullException(nameof(view)); return this; }
    public ForceGraphElement OnReady(Action<ForceGraphHandle> callback) { _onReady = callback ?? throw new ArgumentNullException(nameof(callback)); return this; }
    public Element ToElement()
    {
        ChartingRuntime.Activate();
        var sim = new ForceSimulation().SetNodes(InputNodes).SetLinks(InputLinks).Center(_width / 2, _height / 2).ChargeStrength(_charge).LinkDistance(_distance).InitializePositions().Run(_iterations);
        var nodes = sim.Nodes; var nodeBrush = Brush(_nodeColor); var linkBrush = Brush(_linkColor); var children = new List<Element>();
        foreach (var edge in sim.Links) if (edge.Source >= 0 && edge.Source < nodes.Count && edge.Target >= 0 && edge.Target < nodes.Count) children.Add(D3Line(nodes[edge.Source].X, nodes[edge.Source].Y, nodes[edge.Target].X, nodes[edge.Target].Y) with { Stroke = linkBrush, StrokeThickness = 1 });
        foreach (var node in nodes)
        {
            children.Add(D3Circle(node.X, node.Y, node.Radius) with { Fill = nodeBrush, Stroke = Brushes.White, StrokeThickness = 1 });
            // Keep one label element per node so ForceGraphHandle.SyncPositions can update
            // labels deterministically even when a node has no user-facing text.
            children.Add(Text(node.X + node.Radius + 3, node.Y - 6, node.Label ?? string.Empty, 10, ChartForeground));
        }
        if (_title is not null) children.Add(Text(8, 4, _title, 14, ChartForeground));
        var canvas = D3Canvas(_width, _height, [.. children]);
        if (_title is not null) canvas = canvas.AutomationName(_title);
        if (_description is not null) canvas = canvas.HelpText(_description);
        var validLinkCount = sim.Links.Count(edge => edge.Source >= 0 && edge.Source < nodes.Count && edge.Target >= 0 && edge.Target < nodes.Count);
        if (_onReady is not null) canvas = canvas.ConfigureNative(c => _onReady(new ForceGraphHandle((Canvas)c, sim, validLinkCount, nodes.Count)));
        var result = (Element)canvas;
        return _alternateView is null ? result : Charts.WrapAlternateView(result, _alternateView);
    }
    public static implicit operator Element(ForceGraphElement chart) => chart.ToElement();
}
public sealed class ForceGraphHandle
{
    internal ForceGraphHandle(Canvas canvas, ForceSimulation simulation, int linkCount, int nodeCount)
    {
        Canvas = canvas;
        Simulation = simulation;
        NodeEllipses = canvas.Children.OfType<Ellipse>().ToArray();
        LinkLines = canvas.Children.OfType<Line>().Take(linkCount).ToArray();
        NodeLabels = canvas.Children.OfType<TextBlock>().Take(nodeCount).ToArray();
    }
    public Canvas Canvas { get; } public Ellipse[] NodeEllipses { get; } public Line[] LinkLines { get; } public TextBlock[] NodeLabels { get; } public ForceSimulation Simulation { get; }
    public void SyncPositions()
    {
        var nodes = Simulation.Nodes;
        for (var i = 0; i < Math.Min(nodes.Count, NodeEllipses.Length); i++)
        {
            var node = nodes[i];
            Canvas.SetLeft(NodeEllipses[i], node.X - node.Radius);
            Canvas.SetTop(NodeEllipses[i], node.Y - node.Radius);
        }
        for (var i = 0; i < Math.Min(Simulation.Links.Count, LinkLines.Length); i++)
        {
            var link = Simulation.Links[i];
            if (link.Source < 0 || link.Source >= nodes.Count || link.Target < 0 || link.Target >= nodes.Count) continue;
            LinkLines[i].X1 = nodes[link.Source].X; LinkLines[i].Y1 = nodes[link.Source].Y;
            LinkLines[i].X2 = nodes[link.Target].X; LinkLines[i].Y2 = nodes[link.Target].Y;
        }
        for (var i = 0; i < Math.Min(nodes.Count, NodeLabels.Length); i++)
        {
            var node = nodes[i];
            Canvas.SetLeft(NodeLabels[i], node.X + node.Radius + 3);
            Canvas.SetTop(NodeLabels[i], node.Y - 6);
        }
    }
}
