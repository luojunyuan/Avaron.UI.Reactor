using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Avaron.UI.Reactor.Charting.Accessibility;
using Avaron.UI.Reactor.Charting.D3;
using static Avaron.UI.Reactor.Charting.D3Charts;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Charting;

public enum ChartType { Line, Bar, Area }
public enum ChartAxisType { X, Y }
public record ChartRange(double Start, double End);
public record ChartAxisDescriptor(ChartAxisType AxisType, string? Label, double Min, double Max, string? Units = null);
public record ChartPointDescriptor(string XLabel, double YValue, string? FormattedLabel = null);
public record ChartSeriesDescriptor(string Name, IReadOnlyList<ChartPointDescriptor> Points);
public record ChartViewport(double XMin, double XMax, double YMin, double YMax);

public static partial class Charts
{
    public static ChartElement<T> LineChart<T>(IReadOnlyList<T> data, Func<T, double> x, Func<T, double> y) =>
        new() { Data = data ?? throw new ArgumentNullException(nameof(data)), XAccessor = x ?? throw new ArgumentNullException(nameof(x)), YAccessor = y ?? throw new ArgumentNullException(nameof(y)), ChartType = ChartType.Line };
    public static ChartElement<T> BarChart<T>(IReadOnlyList<T> data, Func<T, double> x, Func<T, double> y) =>
        new() { Data = data ?? throw new ArgumentNullException(nameof(data)), XAccessor = x ?? throw new ArgumentNullException(nameof(x)), YAccessor = y ?? throw new ArgumentNullException(nameof(y)), ChartType = ChartType.Bar };
    public static ChartElement<T> AreaChart<T>(IReadOnlyList<T> data, Func<T, double> x, Func<T, double> y) =>
        new() { Data = data ?? throw new ArgumentNullException(nameof(data)), XAccessor = x ?? throw new ArgumentNullException(nameof(x)), YAccessor = y ?? throw new ArgumentNullException(nameof(y)), ChartType = ChartType.Area };
    public static PieChartElement<T> PieChart<T>(IReadOnlyList<T> data, Func<T, double> value, Func<T, string>? label = null) =>
        new() { Data = data ?? throw new ArgumentNullException(nameof(data)), ValueAccessor = value ?? throw new ArgumentNullException(nameof(value)), LabelAccessor = label };
    public static TreeChartElement<T> TreeChart<T>(T root, Func<T, IEnumerable<T>?> children, Func<T, string>? label = null) =>
        new() { Root = root, ChildrenAccessor = children ?? throw new ArgumentNullException(nameof(children)), LabelAccessor = label };
    public static ForceGraphElement ForceGraph(IReadOnlyList<ForceNode> nodes, IReadOnlyList<ForceLink> links) =>
        new() { InputNodes = nodes ?? throw new ArgumentNullException(nameof(nodes)), InputLinks = links ?? throw new ArgumentNullException(nameof(links)) };
    public static Element WithAlternateView(Element chartElement, Element alternateView) =>
        WrapAlternateView(chartElement, alternateView);

    internal static Element WrapAlternateView(Element chartElement, Element alternateView)
    {
        ArgumentNullException.ThrowIfNull(chartElement);
        ArgumentNullException.ThrowIfNull(alternateView);
        var showingChart = true;
        var alternate = alternateView.IsVisible(false);
        var wrapper = Grid([GridSize.Star()], [GridSize.Star()], chartElement, alternate)
            .ConfigureNative(control =>
            {
                control.Focusable = true;
                AutomationProperties.SetName(control, "Chart alternate view");
            })
            .IsTabStop()
            .OnPreviewKeyDown((sender, args) =>
            {
                var toggle = args.Key == VirtualKey.T ||
                    (args.Key == VirtualKey.F11 && (Keyboard.Modifiers & (ModifierKeys.Alt | ModifierKeys.Shift)) == (ModifierKeys.Alt | ModifierKeys.Shift));
                if (!toggle || sender is not Grid grid || grid.Children.Count < 2) return;
                showingChart = !showingChart;
                grid.Children[0].Visibility = showingChart ? Visibility.Visible : Visibility.Collapsed;
                grid.Children[1].Visibility = showingChart ? Visibility.Collapsed : Visibility.Visible;
                if (showingChart) grid.Children[0].Focus(); else grid.Children[1].Focus();
                args.Handled = true;
            });
        return wrapper;
    }
}

public sealed class ChartElement<T>
{
    internal IReadOnlyList<T> Data { get; init; } = [];
    internal Func<T, double> XAccessor { get; init; } = _ => 0;
    internal Func<T, double> YAccessor { get; init; } = _ => 0;
    internal ChartType ChartType { get; init; }
    private double _width = 400, _height = 300;
    private double _left = 40, _top = 20, _right = 20, _bottom = 30;
    private string _stroke = "#4285f4", _fill = "#4285f4";
    private string? _title;
    private double _strokeWidth = 2, _fillOpacity = .3;
    private bool _showAxes = true, _showGrid = true;
    private Brush? _background;
    private Action<ChartHandle<T>>? _onReady;
    private Action<T, int>? _onPoint;
    private Action<ChartRange>? _onBrush;
    private Func<T, int, string>? _label;
    private string? _description, _xUnits, _yUnits, _xAxisLabel, _yAxisLabel;
    private string[]? _seriesNames;
    private Func<double, Element>? _xTickLabelView, _yTickLabelView;
    private Func<double, string>? _xTickName, _yTickName;
    private bool _xTickInteractive, _yTickInteractive;
    private ChartPalette? _palette;
    private D3Color[]? _colors;
    private Accessibility.MarkerShape[]? _shapes;
    private Accessibility.DashStyle[]? _dashes;
    private bool _colorOnly, _interactive, _disableKeyboard, _tightHitTest, _announceEveryFrame;
    private Color? _focusColor;
    private Element? _alternateView;

    public ChartElement<T> Width(double width) { _width = width; return this; }
    public ChartElement<T> Height(double height) { _height = height; return this; }
    public ChartElement<T> Margin(double left, double top, double right, double bottom) { _left = left; _top = top; _right = right; _bottom = bottom; return this; }
    public ChartElement<T> Stroke(string color) { _stroke = color; return this; }
    public ChartElement<T> Fill(string color) { _fill = color; return this; }
    public ChartElement<T> StrokeWidth(double width) { _strokeWidth = width; return this; }
    public ChartElement<T> FillOpacity(double opacity) { _fillOpacity = opacity; return this; }
    public ChartElement<T> ShowAxes(bool show) { _showAxes = show; return this; }
    public ChartElement<T> ShowGrid(bool show) { _showGrid = show; return this; }
    public ChartElement<T> Title(string title) { _title = title; return this; }
    public ChartElement<T> Description(string description) { _description = description; return this; }
    public ChartElement<T> Units(string? xUnits = null, string? yUnits = null) { _xUnits = xUnits; _yUnits = yUnits; return this; }
    public ChartElement<T> AxisLabel(ChartAxisType axis, string label) { if (axis == ChartAxisType.X) _xAxisLabel = label; else _yAxisLabel = label; return this; }
    public ChartElement<T> XTickLabelView(Func<double, Element> render, Func<double, string>? name = null, bool interactive = false)
    {
        _xTickLabelView = render; _xTickName = name; _xTickInteractive = interactive; return this;
    }
    public ChartElement<T> YTickLabelView(Func<double, Element> render, Func<double, string>? name = null, bool interactive = false)
    {
        _yTickLabelView = render; _yTickName = name; _yTickInteractive = interactive; return this;
    }
    public ChartElement<T> DataLabel(Func<T, int, string> labeller) { _label = labeller; return this; }
    public ChartElement<T> SeriesName(string name) => SeriesNames(name);
    public ChartElement<T> SeriesNames(params string[] names) { _seriesNames = names ?? throw new ArgumentNullException(nameof(names)); return this; }
    public ChartElement<T> SeriesColors(params D3Color[] colors) { _colors = RequireColors(colors); return this; }
    public ChartElement<T> RawColors(params D3Color[] colors) { _colors = RequireColors(colors); return this; }
    public ChartElement<T> Palette(ChartPalette palette) { _palette = palette ?? throw new ArgumentNullException(nameof(palette)); return this; }
    public ChartElement<T> SeriesShapes(params Accessibility.MarkerShape[] shapes) { _shapes = shapes; return this; }
    public ChartElement<T> SeriesDashes(params Accessibility.DashStyle[] dashes) { _dashes = dashes; return this; }
    public ChartElement<T> ColorOnly() { _colorOnly = true; return this; }
    public ChartElement<T> Interactive() { _interactive = true; return this; }
    public ChartElement<T> DisableKeyboard() { _disableKeyboard = true; return this; }
    public ChartElement<T> TightHitTest() { _tightHitTest = true; return this; }
    public ChartElement<T> AnnounceEveryFrame() { _announceEveryFrame = true; return this; }
    public ChartElement<T> FocusColor(Color color) { _focusColor = color; return this; }
    public ChartElement<T> OnPointInvoke(Action<T, int> handler) { _onPoint = handler ?? throw new ArgumentNullException(nameof(handler)); _interactive = true; return this; }
    public ChartElement<T> OnBrushChanged(Action<ChartRange> handler) { _onBrush = handler ?? throw new ArgumentNullException(nameof(handler)); _interactive = true; return this; }
    public ChartElement<T> OnReady(Action<ChartHandle<T>> callback) { _onReady = callback ?? throw new ArgumentNullException(nameof(callback)); return this; }
    public ChartElement<T> AlternateView(Element view) { _alternateView = view ?? throw new ArgumentNullException(nameof(view)); return this; }
    public ChartElement<T> ChartBackground(string background) { _background = D3Charts.Brush(background); return this; }
    public ChartElement<T> ChartBackground(D3Color background) { _background = D3Charts.Brush(background); return this; }
    public ChartElement<T> ChartBackground(Color background) { _background = new SolidColorBrush(background); return this; }
    public Element ToElement()
    {
        ChartingRuntime.Activate();
        var width = SafeDimension(_width);
        var height = SafeDimension(_height);
        var points = Data.Select((item, index) => (item, index, x: XAccessor(item), y: YAccessor(item))).ToArray();
        var plotWidth = width - _left - _right;
        var plotHeight = height - _top - _bottom;
        if (points.Length == 0 || !(plotWidth > 0) || !(plotHeight > 0))
        {
            var empty = D3Canvas(width, height);
            if (_background is not null) empty = empty with { Background = _background };
            if (_title is not null) empty = empty.AutomationName(_title);
            if (_description is not null) empty = empty.HelpText(_description);
            if (_onReady is not null) empty = empty.ConfigureNative(c => _onReady(new ChartHandle<T>((Canvas)c)));
            var emptyResult = (Element)empty;
            return _alternateView is null ? emptyResult : Charts.WrapAlternateView(emptyResult, _alternateView);
        }

        var (xMin, xMax) = FiniteExtent(points, static p => p.x);
        var (yMin, yMax) = FiniteExtent(points, static p => p.y);
        (xMin, xMax) = ExpandConstantDomain(xMin, xMax);
        (yMin, yMax) = ExpandConstantDomain(yMin, yMax);
        var xs = new LinearScale([xMin, xMax], [_left, _left + plotWidth]).Nice();
        var ys = new LinearScale([yMin, yMax], [_top + plotHeight, _top]).Nice();
        var defined = (T item, int _) =>
        {
            var x = XAccessor(item);
            var y = YAccessor(item);
            return double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(xs.Map(x)) && double.IsFinite(ys.Map(y));
        };
        var children = new List<Element>();
        if (_showGrid) children.AddRange(D3Grid(ys, _left, plotWidth));

        D3Color? overrideColor = _colors is { Length: > 0 } ? _colors[0] : _palette is { Count: > 0 } ? _palette[0] : null;
        var stroke = overrideColor is { } color ? D3Charts.Brush(color) : D3Charts.Brush(_stroke);
        var fill = overrideColor is { } fillColor ? D3Charts.Brush(fillColor, SafeOpacity(_fillOpacity)) : D3Charts.Brush(_fill, SafeOpacity(_fillOpacity));
        var dash = _colorOnly ? Accessibility.DashStyle.Solid : _dashes is { Length: > 0 } ? _dashes[0] : _palette?.GetDash(0) ?? ChartSeriesDash(0);
        var dashArray = ChartPalette.GetDashArray(dash);
        if (ChartType == ChartType.Line)
        {
            var line = D3LinePath(Data, item => xs.Map(XAccessor(item)), item => ys.Map(YAccessor(item)), stroke, _strokeWidth, defined: defined);
            if (dashArray.Length > 0) line = line with { StrokeDashArray = new DoubleCollection(dashArray) };
            children.Add(line with { Key = "series-line" });
        }
        else if (ChartType == ChartType.Area)
        {
            var baseline = ys.Map(0);
            if (!double.IsFinite(baseline)) baseline = _top + plotHeight;
            var areaGenerator = AreaGenerator.Create<T>(item => xs.Map(XAccessor(item)), _ => baseline, item => ys.Map(YAccessor(item)))
                .SetDefined(defined);
            var area = D3Path(areaGenerator.Generate(Data), stroke, fill, _strokeWidth);
            var outline = D3LinePath(Data, item => xs.Map(XAccessor(item)), item => ys.Map(YAccessor(item)), stroke, _strokeWidth, defined: defined);
            if (dashArray.Length > 0) { area = area with { StrokeDashArray = new DoubleCollection(dashArray) }; outline = outline with { StrokeDashArray = new DoubleCollection(dashArray) }; }
            children.Add(area with { Key = "series-area" });
            children.Add(outline with { Key = "series-area-outline" });
        }
        else
        {
            var baseline = ys.Map(0);
            if (!double.IsFinite(baseline)) baseline = _top + plotHeight;
            var barWidth = points.Length > 1 ? Math.Abs(xs.Map(points[1].x) - xs.Map(points[0].x)) * .8 : Math.Min(20, plotWidth * .8);
            barWidth = Math.Max(1, Math.Min(plotWidth, SafeDimension(barWidth)));
            foreach (var p in points)
            {
                var x = xs.Map(p.x);
                var y = ys.Map(p.y);
                if (!double.IsFinite(x) || !double.IsFinite(y)) continue;
                var top = Math.Min(y, baseline);
                var bar = D3Rect(x - barWidth / 2, top, barWidth, Math.Abs(y - baseline)) with { Fill = fill, Stroke = stroke, StrokeThickness = _strokeWidth, Key = $"bar-{p.index}" };
                children.Add(AttachPointInteraction(bar, p.item, p.index, _interactive || _onPoint is not null));
            }
        }
        bool pointInteraction = _interactive || _onPoint is not null;
        if (ChartType != ChartType.Bar)
        {
            if (!_colorOnly)
            {
                var marker = _shapes is { Length: > 0 } ? _shapes[0] : _palette?.GetMarker(0) ?? ChartSeriesMarker(0);
                foreach (var p in points.Where(p => defined(p.item, p.index)))
                {
                    var markerElement = marker == Accessibility.MarkerShape.Square
                        ? (Element)(D3Rect(xs.Map(p.x) - 3, ys.Map(p.y) - 3, 6, 6) with { Fill = stroke, Stroke = Brushes.White, StrokeThickness = 1, Key = $"marker-{p.index}" })
                        : (D3Circle(xs.Map(p.x), ys.Map(p.y), 3) with { Fill = stroke, Stroke = Brushes.White, StrokeThickness = 1, Key = $"marker-{p.index}" });
                    children.Add(markerElement);
                }
            }
            if (pointInteraction)
            {
                var hitRadius = _tightHitTest ? 4 : 9;
                foreach (var p in points.Where(p => defined(p.item, p.index)))
                    children.Add(AttachPointInteraction(D3Circle(xs.Map(p.x), ys.Map(p.y), hitRadius) with
                    {
                        Fill = Brushes.Transparent, Stroke = Brushes.Transparent, StrokeThickness = 0, Key = $"hit-{p.index}",
                    }, p.item, p.index, interactive: true));
            }
        }
        if (_label is not null)
            foreach (var p in points.Where(p => defined(p.item, p.index)))
                children.Add(Text(xs.Map(p.x), ys.Map(p.y) - 16, _label(p.item, p.index), 10, ChartForeground).WithKey($"label-{p.index}"));
        if (_title is not null) children.Add(Text(_left, 0, _title, 14, ChartForeground).WithKey("chart-title"));
        if (_xAxisLabel is not null || _xUnits is not null)
            children.Add(TextCenter(_left, height - 16, string.Join(" ", new[] { _xAxisLabel, _xUnits }.Where(static x => !string.IsNullOrWhiteSpace(x))), plotWidth, 10, ChartForeground).WithKey("x-axis-label"));
        if (_yAxisLabel is not null || _yUnits is not null)
            children.Add(Text(2, _top, string.Join(" ", new[] { _yAxisLabel, _yUnits }.Where(static x => !string.IsNullOrWhiteSpace(x))), 10, ChartForeground).WithKey("y-axis-label"));
        if (_seriesNames is { Length: > 0 })
            children.AddRange(D3Legend(_left, Math.Max(2, _top - 18), _seriesNames.Select((name, i) => (name, _colors is { Length: > 0 } ? D3Charts.Brush(_colors[i % _colors.Length]) : _palette is { Count: > 0 } ? D3Charts.Brush(_palette[i]) : ChartSeries(i)))));

        if (_showAxes) children.AddRange(D3Axes(xs, ys, _left, _top, plotWidth, plotHeight,
            xTickLabel: _xTickLabelView, yTickLabel: _yTickLabelView,
            xTickName: _xTickName, yTickName: _yTickName,
            xTickInteractive: _xTickInteractive, yTickInteractive: _yTickInteractive));
        var canvas = D3Canvas(width, height, [.. children]);
        if (_background is not null) canvas = canvas with { Background = _background };
        bool rootInteractive = _interactive || _onPoint is not null || _onBrush is not null;
        if (_title is not null) canvas = canvas.AutomationName(_title);
        if (_description is not null) canvas = canvas.HelpText(_description);
        if (_announceEveryFrame) canvas = canvas.LiveRegion(AutomationLiveSetting.Polite);
        if (rootInteractive)
        {
            canvas = canvas.ConfigureNative(control => { control.Focusable = !_disableKeyboard; control.Cursor = Cursors.Hand; });
            if (!_disableKeyboard) canvas = canvas.IsTabStop();
        }
        if (_onBrush is not null)
        {
            bool brushing = false;
            double brushStart = 0;
            ChartRange CurrentRange(object sender, PointerRoutedEventArgs args)
            {
                var input = (IInputElement)sender;
                var current = xs.Invert(args.GetPosition(input).X);
                var start = xs.Invert(brushStart);
                return start <= current ? new ChartRange(start, current) : new ChartRange(current, start);
            }
            canvas = canvas.OnPointerPressed((sender, args) =>
            {
                if (args.ChangedButton != MouseButton.Left) return;
                brushStart = args.GetPosition((IInputElement)sender).X;
                brushing = true;
                ((UIElement)sender).CaptureMouse();
                _onBrush(CurrentRange(sender, args));
            }).OnPointerMoved((sender, args) => { if (brushing) _onBrush(CurrentRange(sender, args)); })
            .OnPointerReleased((sender, args) =>
            {
                if (!brushing) return;
                brushing = false;
                ((UIElement)sender).ReleaseMouseCapture();
                _onBrush(CurrentRange(sender, args));
            });
        }
        if (_onReady is not null) canvas = canvas.ConfigureNative(c => _onReady(new ChartHandle<T>((Canvas)c)));
        var result = (Element)canvas;
        return _alternateView is null ? result : Charts.WrapAlternateView(result, _alternateView);
    }

    private static double SafeDimension(double value) => double.IsFinite(value) && value > 0 ? value : 0;
    private static double SafeOpacity(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
    private static (double min, double max) ExpandConstantDomain(double min, double max)
    {
        if (!double.IsFinite(min) || !double.IsFinite(max)) return (0, 1);
        if (min == max) { var delta = min == 0 ? .5 : Math.Abs(min) * .05; return (min - delta, max + delta); }
        return min < max ? (min, max) : (max, min);
    }
    private static (double min, double max) FiniteExtent<TPoint>(IEnumerable<TPoint> points, Func<TPoint, double> accessor)
    {
        var values = points.Select(accessor).Where(double.IsFinite).ToArray();
        return values.Length == 0 ? (0, 1) : (values.Min(), values.Max());
    }
    private Element AttachPointInteraction(Element point, T item, int index, bool interactive)
    {
        if (!interactive) return point;
        var result = point.ConfigureNative(control =>
        {
            control.Focusable = !_disableKeyboard;
            control.Cursor = Cursors.Hand;
        });
        result = result.IsTabStop(!_disableKeyboard);
        if (_onPoint is not null)
            result = result.OnTapped((_, _) => _onPoint(item, index));
        if (!_disableKeyboard && _onPoint is not null)
            result = result.OnKeyDown((_, args) =>
            {
                if (args.Key is VirtualKey.Enter or VirtualKey.Space)
                {
                    _onPoint(item, index);
                    args.Handled = true;
                }
            });
        if (_focusColor is { } focus)
        {
            result = result.OnGotFocus((sender, _) =>
            {
                if (sender is Shape shape) { shape.Stroke = new SolidColorBrush(focus); shape.StrokeThickness = 2; }
            }).OnLostFocus((sender, _) =>
            {
                if (sender is Shape shape) { shape.Stroke = Brushes.Transparent; shape.StrokeThickness = 0; }
            });
        }
        return result;
    }
    internal static D3Color[] RequireColors(D3Color[] colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (colors.Length == 0) throw new ArgumentException("At least one color is required.", nameof(colors));
        return [.. colors];
    }
    public static implicit operator Element(ChartElement<T> chart) => chart.ToElement();
}

public sealed class ChartHandle<T>
{
    internal ChartHandle(Canvas canvas) { Canvas = canvas; }
    public Canvas Canvas { get; }
}

public readonly record struct PieSliceLayout(int Index, double Value, double Fraction, double CentroidX, double CentroidY, double StartAngle, double EndAngle, double InnerRadius, double OuterRadius, D3Color Color);
public sealed class PieChartElement<T>
{
    internal IReadOnlyList<T> Data { get; init; } = [];
    internal Func<T, double> ValueAccessor { get; init; } = _ => 0;
    internal Func<T, string>? LabelAccessor { get; init; }
    private double _width = 300, _height = 300, _innerRadius, _padAngle = .02, _labelOffset;
    private string? _title, _description; private Brush? _background; private ChartPalette? _palette; private D3Color[]? _colors;
    private string[]? _seriesNames; private bool _colorOnly; private Element? _alternateView;
    private Action<PieChartHandle<T>>? _onReady; private Func<T, int, string>? _dataLabel; private Func<T, PieSliceLayout, Element>? _labelView;
    private Func<T, string>? _labelName; private bool _labelInteractive;
    public PieChartElement<T> Width(double width) { _width = width; return this; } public PieChartElement<T> Height(double height) { _height = height; return this; }
    public PieChartElement<T> InnerRadius(double radius) { _innerRadius = radius; return this; } public PieChartElement<T> PadAngle(double angle) { _padAngle = angle; return this; }
    public PieChartElement<T> LabelRadiusOffset(double offset) { _labelOffset = offset; return this; }
    public PieChartElement<T> SetColors(params D3Color[] colors) { _colors = colors is { Length: > 0 } ? [.. colors] : null; return this; } public PieChartElement<T> Palette(ChartPalette palette) { _palette = palette ?? throw new ArgumentNullException(nameof(palette)); return this; }
    public PieChartElement<T> SeriesNames(params string[] names) { _seriesNames = names ?? throw new ArgumentNullException(nameof(names)); return this; } public PieChartElement<T> ColorOnly() { _colorOnly = true; return this; }
    public PieChartElement<T> Title(string title) { _title = title; return this; } public PieChartElement<T> Description(string description) { _description = description; return this; }
    public PieChartElement<T> DataLabel(Func<T, int, string> labeller) { _dataLabel = labeller; return this; }
    public PieChartElement<T> LabelView(Func<T, PieSliceLayout, Element> render, Func<T, string>? name = null, bool interactive = false) { _labelView = render ?? throw new ArgumentNullException(nameof(render)); _labelName = name; _labelInteractive = interactive; return this; }
    public PieChartElement<T> OnReady(Action<PieChartHandle<T>> callback) { _onReady = callback ?? throw new ArgumentNullException(nameof(callback)); return this; }
    public PieChartElement<T> AlternateView(Element view) { _alternateView = view ?? throw new ArgumentNullException(nameof(view)); return this; }
    public PieChartElement<T> ChartBackground(string background) { _background = D3Charts.Brush(background); return this; } public PieChartElement<T> ChartBackground(D3Color background) { _background = D3Charts.Brush(background); return this; } public PieChartElement<T> ChartBackground(Color background) { _background = new SolidColorBrush(background); return this; }
    public Element ToElement()
    {
        ChartingRuntime.Activate();
        var width = double.IsFinite(_width) && _width > 0 ? _width : 0;
        var height = double.IsFinite(_height) && _height > 0 ? _height : 0;
        var radius = Math.Min(width, height) / 2 - 10;
        var cx = width / 2;
        var cy = height / 2;
        var colors = _colors ?? (_palette?.Colors.ToArray() ?? D3Charts.Palette.ToArray());
        if (colors.Length == 0) colors = D3Charts.Palette.ToArray();
        if (Data.Count == 0 || !(radius > 0))
        {
            var empty = D3Canvas(width, height);
            if (_background is not null) empty = empty with { Background = _background };
            if (_title is not null) empty = empty.AutomationName(_title);
            if (_description is not null) empty = empty.HelpText(_description);
            if (_onReady is not null) empty = empty.ConfigureNative(c => _onReady(new PieChartHandle<T>((Canvas)c)));
            var emptyResult = (Element)empty;
            return _alternateView is null ? emptyResult : Charts.WrapAlternateView(emptyResult, _alternateView);
        }
        var innerRadius = double.IsFinite(_innerRadius) && _innerRadius > 0 ? Math.Min(_innerRadius, radius) : 0;
        var padAngle = double.IsFinite(_padAngle) ? _padAngle : 0;
        var labelOffset = double.IsFinite(_labelOffset) ? _labelOffset : 0;
        var arcs = PieGenerator.Generate(Data, ValueAccessor, true, padAngle); var children = new List<Element>();
        var total = arcs.Sum(a => double.IsFinite(a.Value) && a.Value > 0 ? a.Value : 0);
        foreach (var (arc, i) in arcs.Select((a, i) => (a, i)))
        {
            var color = colors[i % colors.Length];
            children.Add(D3ArcPath(arc.StartAngle, arc.EndAngle, cx, cy, innerRadius, radius, arc.PadAngle, D3Charts.Brush(color), _colorOnly ? null : D3Charts.Brush("#ffffff"), 1) with { Key = $"pie-slice-{arc.Index}" });
            var mid = (arc.StartAngle + arc.EndAngle) / 2;
            var centroidRadius = (innerRadius + radius) / 2;
            var rr = centroidRadius + labelOffset;
            var layout = new PieSliceLayout(arc.Index, double.IsFinite(arc.Value) ? arc.Value : 0, total == 0 ? 0 : (double.IsFinite(arc.Value) ? arc.Value / total : 0), cx + rr * Math.Sin(mid), cy - rr * Math.Cos(mid), arc.StartAngle, arc.EndAngle, innerRadius, radius, color);
            if (_labelView is not null)
            {
                var label = _labelView(arc.Data, layout).CenterAt(layout.CentroidX, layout.CentroidY).WithKey($"pie-label-{arc.Index}");
                if (_labelInteractive && _labelName is not null) label = label.AutomationName(_labelName(arc.Data));
                if (!_labelInteractive) label = label.AccessibilityHidden().IsTabStop(false).IsHitTestVisible(false);
                children.Add(label);
            }
            else if (LabelAccessor is not null || _dataLabel is not null)
                children.Add(Text(layout.CentroidX - 10, layout.CentroidY - 7, LabelAccessor?.Invoke(arc.Data) ?? _dataLabel!(arc.Data, i), 10, ChartForeground).WithKey($"pie-label-{arc.Index}"));
        }
        if (_title is not null) children.Add(Text(8, 4, _title, 14, ChartForeground).WithKey("chart-title"));
        if (_seriesNames is { Length: > 0 }) children.AddRange(D3Legend(8, 24, _seriesNames.Select((name, i) => (name, D3Charts.Brush(colors[i % colors.Length])))));
        var canvas = D3Canvas(width, height, [.. children]);
        if (_background is not null) canvas = canvas with { Background = _background };
        if (_title is not null) canvas = canvas.AutomationName(_title);
        if (_description is not null) canvas = canvas.HelpText(_description);
        if (_onReady is not null) canvas = canvas.ConfigureNative(c => _onReady(new PieChartHandle<T>((Canvas)c)));
        var result = (Element)canvas;
        return _alternateView is null ? result : Charts.WrapAlternateView(result, _alternateView);
    }
    public static implicit operator Element(PieChartElement<T> chart) => chart.ToElement();
}
public sealed class PieChartHandle<T> { internal PieChartHandle(Canvas canvas) { Canvas = canvas; } public Canvas Canvas { get; } }
