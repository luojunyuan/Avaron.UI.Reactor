using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Avaron.UI.Reactor.Charting.D3;
using static Avaron.UI.Reactor.Charting.D3Charts;

namespace Avaron.UI.Reactor.Charting;

/// <summary>Tree diagram element backed by WPF Canvas primitives.</summary>
public sealed class TreeChartElement<T>
{
    internal T Root { get; init; } = default!;
    internal Func<T, IEnumerable<T>?> ChildrenAccessor { get; init; } = _ => null;
    internal Func<T, string>? LabelAccessor { get; init; }

    private double _width = 600;
    private double _height = 400;
    private string _linkColor = "#999999";
    private string _nodeColor = "#4285f4";
    private double _nodeRadius = 6;
    private string? _title;
    private string? _description;
    private Element? _alternateView;
    private Action<TreeChartHandle>? _onReady;

    public TreeChartElement<T> Width(double width) { _width = width; return this; }
    public TreeChartElement<T> Height(double height) { _height = height; return this; }
    public TreeChartElement<T> LinkColor(string color) { _linkColor = color; return this; }
    public TreeChartElement<T> NodeColor(string color) { _nodeColor = color; return this; }
    public TreeChartElement<T> NodeRadius(double radius) { _nodeRadius = radius; return this; }
    public TreeChartElement<T> Title(string title) { _title = title; return this; }
    public TreeChartElement<T> Description(string description) { _description = description; return this; }
    public TreeChartElement<T> AlternateView(Element view) { _alternateView = view ?? throw new ArgumentNullException(nameof(view)); return this; }
    public TreeChartElement<T> OnReady(Action<TreeChartHandle> callback) { _onReady = callback ?? throw new ArgumentNullException(nameof(callback)); return this; }

    public Element ToElement()
    {
        ChartingRuntime.Activate();
        var width = SafeDimension(_width);
        var height = SafeDimension(_height);
        var canvas = BuildCanvas(width, height);
        var result = (Element)canvas;
        return _alternateView is null ? result : Charts.WrapAlternateView(result, _alternateView);
    }

    private CanvasElement BuildCanvas(double width, double height)
    {
        var hasRoom = width > 2 * TreeLayout.Margin && height > 2 * TreeLayout.Margin;
        var children = new List<Element>();
        if (hasRoom)
        {
            var layout = TreeLayout.Create<T>().Size(width, height);
            var root = layout.Hierarchy(Root, ChildrenAccessor);
            layout.Layout(root);
            var nodes = root.Descendants().ToArray();
            var linkBrush = Brush(_linkColor);
            var nodeBrush = Brush(_nodeColor);
            var radius = Math.Max(0, SafeDimension(_nodeRadius));

            foreach (var node in nodes)
            foreach (var child in node.Children)
                children.Add(D3Link(node.X, node.Y, child.X, child.Y, linkBrush, 1.5)
                    .WithKey($"tree-link-{NodeIndex(nodes, node)}-{NodeIndex(nodes, child)}"));

            foreach (var (node, index) in nodes.Select((node, index) => (node, index)))
            {
                var nodeElement = D3Circle(node.X, node.Y, radius) with
                {
                    Fill = node.Children.Count == 0 ? Brushes.White : nodeBrush,
                    Stroke = nodeBrush,
                    StrokeThickness = 2,
                    Key = $"tree-node-{index}",
                };
                children.Add(nodeElement);
                if (LabelAccessor is not null)
                {
                    var text = LabelAccessor(node.Data) ?? string.Empty;
                    var labelX = node.Children.Count == 0 ? node.X + radius + 4 : node.X - 15;
                    var labelY = node.Children.Count == 0 ? node.Y - 6 : node.Y - radius - 14;
                    children.Add(Text(labelX, labelY, text, 10, ChartForeground).WithKey($"tree-label-{index}"));
                }
            }
        }

        if (_title is not null) children.Add(Text(8, 4, _title, 14, ChartForeground).WithKey("tree-title"));
        var canvas = D3Canvas(width, height, [.. children]);
        if (_title is not null) canvas = canvas.AutomationName(_title);
        if (_description is not null) canvas = canvas.HelpText(_description);
        if (_onReady is not null) canvas = canvas.ConfigureNative(c => _onReady(new TreeChartHandle((Canvas)c)));
        return canvas;
    }

    private static int NodeIndex(IReadOnlyList<TreeNode<T>> nodes, TreeNode<T> node)
    {
        for (var i = 0; i < nodes.Count; i++) if (ReferenceEquals(nodes[i], node)) return i;
        return -1;
    }
    private static double SafeDimension(double value) => double.IsFinite(value) && value > 0 ? value : 0;

    public static implicit operator Element(TreeChartElement<T> chart) => chart.ToElement();
}

public sealed class TreeChartHandle
{
    internal TreeChartHandle(Canvas canvas) => Canvas = canvas;
    public Canvas Canvas { get; }
}

/// <summary>Force-directed graph rendered into a WPF Canvas.</summary>
public sealed class ForceGraphElement
{
    internal IReadOnlyList<ForceNode> InputNodes { get; init; } = [];
    internal IReadOnlyList<ForceLink> InputLinks { get; init; } = [];

    private double _width = 600;
    private double _height = 400;
    private string _linkColor = "#cccccc";
    private string _nodeColor = "#4285f4";
    private double _chargeStrength = -100;
    private double _linkDistance = 60;
    private int _iterations = 300;
    private string? _title;
    private string? _description;
    private Element? _alternateView;
    private Action<ForceGraphHandle>? _onReady;
    private ForceSimulation? _simulation;
    private IReadOnlyList<ForceNode>? _simulationNodes;
    private IReadOnlyList<ForceLink>? _simulationLinks;
    private double _simulationWidth;
    private double _simulationHeight;

    public ForceGraphElement Width(double width) { _width = width; return this; }
    public ForceGraphElement Height(double height) { _height = height; return this; }
    public ForceGraphElement LinkColor(string color) { _linkColor = color; return this; }
    public ForceGraphElement NodeColor(string color) { _nodeColor = color; return this; }
    public ForceGraphElement Charge(double strength) { _chargeStrength = strength; return this; }
    public ForceGraphElement Distance(double distance) { _linkDistance = distance; return this; }
    public ForceGraphElement Iterations(int count) { _iterations = count; return this; }
    public ForceGraphElement Title(string title) { _title = title; return this; }
    public ForceGraphElement Description(string description) { _description = description; return this; }
    public ForceGraphElement AlternateView(Element view) { _alternateView = view ?? throw new ArgumentNullException(nameof(view)); return this; }
    public ForceGraphElement OnReady(Action<ForceGraphHandle> callback) { _onReady = callback ?? throw new ArgumentNullException(nameof(callback)); return this; }

    public Element ToElement()
    {
        ChartingRuntime.Activate();
        var chart = new XamlHostElement(
            () => new Canvas(),
            control => RenderCanvas((Canvas)control)) { TypeKey = "ChartingD3Force" };
        Element result = chart;
        return _alternateView is null ? result : Charts.WrapAlternateView(result, _alternateView);
    }

    private void RenderCanvas(Canvas canvas)
    {
        var width = SafeDimension(_width);
        var height = SafeDimension(_height);
        canvas.Width = width;
        canvas.Height = height;
        canvas.Background = Brushes.Transparent;
        canvas.Children.Clear();
        var simulation = EnsureSimulation(width, height);
        var nodeBrush = Brush(_nodeColor);
        var linkBrush = Brush(_linkColor);
        var validLines = new List<Line>();
        foreach (var (link, index) in simulation.Links.Select((link, index) => (link, index)))
        {
            if (!ValidLink(link, simulation.Nodes.Count)) continue;
            var source = simulation.Nodes[link.Source];
            var target = simulation.Nodes[link.Target];
            var line = new Line
            {
                X1 = source.X,
                Y1 = source.Y,
                X2 = target.X,
                Y2 = target.Y,
                Stroke = linkBrush,
                StrokeThickness = 1,
                Tag = index,
            };
            validLines.Add(line);
            canvas.Children.Add(line);
        }

        var ellipses = new List<Ellipse>(simulation.Nodes.Count);
        var labels = new List<TextBlock>(simulation.Nodes.Count);
        foreach (var (node, index) in simulation.Nodes.Select((node, index) => (node, index)))
        {
            var radius = Math.Max(0, SafeDimension(node.Radius));
            var ellipse = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Fill = nodeBrush,
                Stroke = Brushes.White,
                StrokeThickness = 1,
                Tag = index,
            };
            Canvas.SetLeft(ellipse, node.X - radius);
            Canvas.SetTop(ellipse, node.Y - radius);
            ellipses.Add(ellipse);
            canvas.Children.Add(ellipse);

            var label = new TextBlock
            {
                Text = node.Label ?? string.Empty,
                FontSize = 10,
                Foreground = ChartForeground,
                IsHitTestVisible = false,
                Tag = index,
            };
            Canvas.SetLeft(label, node.X + radius + 3);
            Canvas.SetTop(label, node.Y - 6);
            labels.Add(label);
            canvas.Children.Add(label);
        }
        if (_title is not null)
        {
            var title = new TextBlock { Text = _title, FontSize = 14, Foreground = ChartForeground };
            Canvas.SetLeft(title, 8);
            Canvas.SetTop(title, 4);
            canvas.Children.Add(title);
        }
        if (_title is not null) System.Windows.Automation.AutomationProperties.SetName(canvas, _title);
        if (_description is not null) System.Windows.Automation.AutomationProperties.SetHelpText(canvas, _description);
        _onReady?.Invoke(new ForceGraphHandle(canvas, simulation, ellipses.ToArray(), validLines.ToArray(), labels.ToArray()));
    }

    private ForceSimulation EnsureSimulation(double width, double height)
    {
        if (_simulation is null || !InputsMatchSimulation())
        {
            _simulation = new ForceSimulation()
                .SetNodes(InputNodes)
                .SetLinks(InputLinks)
                .Center(width / 2, height / 2)
                .ChargeStrength(_chargeStrength)
                .LinkDistance(_linkDistance)
                .CollisionRadius(12)
                .InitializePositions()
                .Run(Math.Max(0, _iterations));
            _simulationNodes = InputNodes;
            _simulationLinks = InputLinks;
            _simulationWidth = width;
            _simulationHeight = height;
            return _simulation;
        }
        if (width != _simulationWidth || height != _simulationHeight)
        {
            var dx = (width - _simulationWidth) / 2;
            var dy = (height - _simulationHeight) / 2;
            foreach (var node in _simulation.Nodes)
            {
                if (node.Fx is null) node.X += dx;
                if (node.Fy is null) node.Y += dy;
            }
            _simulation.Center(width / 2, height / 2);
            _simulationWidth = width;
            _simulationHeight = height;
        }
        return _simulation;
    }

    private bool InputsMatchSimulation()
    {
        if (!ReferenceEquals(_simulationNodes, InputNodes) || !ReferenceEquals(_simulationLinks, InputLinks) || _simulation is null) return false;
        if (_simulation.Nodes.Count != InputNodes.Count || _simulation.Links.Count != InputLinks.Count) return false;
        for (var i = 0; i < InputLinks.Count; i++) if (!Equals(_simulation.Links[i], InputLinks[i])) return false;
        for (var i = 0; i < InputNodes.Count; i++) if (!ReferenceEquals(_simulation.Nodes[i], InputNodes[i])) return false;
        return true;
    }

    private static bool ValidLink(ForceLink link, int count) => link.Source >= 0 && link.Source < count && link.Target >= 0 && link.Target < count;
    private static double SafeDimension(double value) => double.IsFinite(value) && value > 0 ? value : 0;
    public static implicit operator Element(ForceGraphElement chart) => chart.ToElement();
}

public sealed class ForceGraphHandle
{
    private readonly int[] _linkIndices;
    internal ForceGraphHandle(Canvas canvas, ForceSimulation simulation, Ellipse[] ellipses, Line[] lines, TextBlock[] labels)
    {
        Canvas = canvas;
        Simulation = simulation;
        NodeEllipses = ellipses;
        LinkLines = lines;
        NodeLabels = labels;
        _linkIndices = lines.Select(static line => line.Tag is int index ? index : -1).ToArray();
    }
    public Canvas Canvas { get; }
    public Ellipse[] NodeEllipses { get; }
    public Line[] LinkLines { get; }
    public TextBlock[] NodeLabels { get; }
    public ForceSimulation Simulation { get; }

    public void SyncPositions()
    {
        var nodes = Simulation.Nodes;
        for (var i = 0; i < Math.Min(nodes.Count, NodeEllipses.Length); i++)
        {
            var node = nodes[i];
            Canvas.SetLeft(NodeEllipses[i], node.X - node.Radius);
            Canvas.SetTop(NodeEllipses[i], node.Y - node.Radius);
            if (i < NodeLabels.Length)
            {
                Canvas.SetLeft(NodeLabels[i], node.X + node.Radius + 3);
                Canvas.SetTop(NodeLabels[i], node.Y - 6);
            }
        }
        for (var i = 0; i < LinkLines.Length; i++)
        {
            var linkIndex = _linkIndices[i];
            if (linkIndex < 0 || linkIndex >= Simulation.Links.Count) continue;
            var link = Simulation.Links[linkIndex];
            if (link.Source < 0 || link.Source >= nodes.Count || link.Target < 0 || link.Target >= nodes.Count) continue;
            LinkLines[i].X1 = nodes[link.Source].X;
            LinkLines[i].Y1 = nodes[link.Source].Y;
            LinkLines[i].X2 = nodes[link.Target].X;
            LinkLines[i].Y2 = nodes[link.Target].Y;
        }
    }
}
