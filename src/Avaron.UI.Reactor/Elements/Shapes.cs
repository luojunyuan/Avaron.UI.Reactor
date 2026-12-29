using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace Avaron.UI.Reactor;

public sealed record RectangleElement(
    Brush? Fill = null,
    double? RadiusX = null,
    double? RadiusY = null,
    Brush? Stroke = null,
    double? StrokeThickness = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Action<Rectangle>[] Setters { get; init; } = [];
    public RectangleElement Set(Action<Rectangle> configure) => this with { Setters = [.. Setters, configure] };
    public static RectangleElement Rectangle(Brush? fill = null, double? radiusX = null,
        double? radiusY = null, Brush? stroke = null, double? strokeThickness = null) =>
        new(fill, radiusX, radiusY, stroke, strokeThickness);

    public RectangleElement() : this(null, null, null, null, null) { }

    internal override FrameworkElement Create() => new Rectangle();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var shape = (Rectangle)control;
        shape.Fill = Fill;
        shape.Stroke = Stroke;
        shape.StrokeThickness = StrokeThickness ?? 1;
        shape.RadiusX = RadiusX ?? 0;
        shape.RadiusY = RadiusY ?? 0;
        Reconciler.ApplySetters(Setters, shape);
    }
}

public sealed record EllipseElement(
    Brush? Fill = null,
    Brush? Stroke = null,
    double? StrokeThickness = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Action<Ellipse>[] Setters { get; init; } = [];
    public EllipseElement Set(Action<Ellipse> configure) => this with { Setters = [.. Setters, configure] };
    public static EllipseElement Ellipse(Brush? fill = null, Brush? stroke = null,
        double? strokeThickness = null) => new(fill, stroke, strokeThickness);

    public EllipseElement() : this(null, null, null) { }

    internal override FrameworkElement Create() => new Ellipse();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var shape = (Ellipse)control;
        shape.Fill = Fill;
        shape.Stroke = Stroke;
        shape.StrokeThickness = StrokeThickness ?? 1;
        Reconciler.ApplySetters(Setters, shape);
    }
}

public sealed record LineElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Brush? Stroke { get; init; }
    public double StrokeThickness { get; init; } = 1;
    public double X1 { get; init; }
    public double X2 { get; init; }
    public double Y1 { get; init; }
    public double Y2 { get; init; }

    internal override FrameworkElement Create() => new Line();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var shape = (Line)control;
        shape.Stroke = Stroke;
        shape.StrokeThickness = StrokeThickness;
        shape.X1 = X1;
        shape.X2 = X2;
        shape.Y1 = Y1;
        shape.Y2 = Y2;
    }
}

public sealed record PathElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Brush? Fill { get; init; }
    public Brush? Stroke { get; init; }
    public double StrokeThickness { get; init; } = 1;
    public PenLineCap StrokeDashCap { get; init; }
    public PenLineCap StrokeStartLineCap { get; init; }
    public PenLineCap StrokeEndLineCap { get; init; }
    public PenLineJoin StrokeLineJoin { get; init; }
    public double StrokeDashOffset { get; init; }
    public double StrokeMiterLimit { get; init; } = 10;
    public DoubleCollection? StrokeDashArray { get; init; }
    public string? PathDataString { get; init; }
    public Geometry? Data { get; init; }
    public Transform? RenderTransform { get; init; }
    public FillRule FillRule { get; init; }

    internal override FrameworkElement Create() => new Path();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var shape = (Path)control;
        shape.Fill = Fill;
        shape.Stroke = Stroke;
        shape.StrokeThickness = StrokeThickness;
        shape.StrokeDashCap = StrokeDashCap;
        shape.StrokeStartLineCap = StrokeStartLineCap;
        shape.StrokeEndLineCap = StrokeEndLineCap;
        shape.StrokeLineJoin = StrokeLineJoin;
        shape.StrokeDashOffset = StrokeDashOffset;
        shape.StrokeMiterLimit = StrokeMiterLimit;
        shape.StrokeDashArray = StrokeDashArray;
        var data = Data ?? (PathDataString == null ? null : Geometry.Parse(PathDataString));
        if (data is PathGeometry path && path.FillRule != FillRule)
        {
            var copy = path.Clone();
            copy.FillRule = FillRule;
            data = copy;
        }
        else if (data is StreamGeometry stream && stream.FillRule != FillRule)
        {
            var copy = stream.Clone();
            copy.FillRule = FillRule;
            data = copy;
        }
        shape.Data = data;
        shape.RenderTransform = RenderTransform ?? Transform.Identity;
    }
}

public static partial class Factories
{
    public static RectangleElement Rectangle() => new();
    public static EllipseElement Ellipse() => new();
    public static LineElement Line(double x1, double y1, double x2, double y2) =>
        new() { X1 = x1, X2 = x2, Y1 = y1, Y2 = y2 };
    public static PathElement Path2D() => new();
}

public static partial class ElementExtensions
{
    public static RectangleElement Set(this RectangleElement el, Action<Rectangle> configure) =>
        el.Set(configure);
    public static RectangleElement Fill(this RectangleElement el, Brush brush) => el with { Fill = brush };
    public static RectangleElement Stroke(this RectangleElement el, Brush brush) => el with { Stroke = brush };
    public static RectangleElement StrokeThickness(this RectangleElement el, double thickness) => el with { StrokeThickness = thickness };
    public static RectangleElement RadiusX(this RectangleElement el, double radiusX) => el with { RadiusX = radiusX };
    public static RectangleElement RadiusY(this RectangleElement el, double radiusY) => el with { RadiusY = radiusY };

    public static EllipseElement Set(this EllipseElement el, Action<Ellipse> configure) =>
        el.Set(configure);
    public static EllipseElement Fill(this EllipseElement el, Brush brush) => el with { Fill = brush };
    public static EllipseElement Stroke(this EllipseElement el, Brush brush) => el with { Stroke = brush };
    public static EllipseElement StrokeThickness(this EllipseElement el, double thickness) => el with { StrokeThickness = thickness };

    public static LineElement Set(this LineElement el, Action<Line> configure) =>
        el.ConfigureNative(c => configure((Line)c));
    public static LineElement Stroke(this LineElement el, Brush brush) => el with { Stroke = brush };
    public static LineElement StrokeThickness(this LineElement el, double thickness) => el with { StrokeThickness = thickness };

    public static PathElement Set(this PathElement el, Action<Path> configure) =>
        el.ConfigureNative(c => configure((Path)c));
    public static PathElement Fill(this PathElement el, Brush brush) => el with { Fill = brush };
    public static PathElement Stroke(this PathElement el, Brush brush) => el with { Stroke = brush };
    public static PathElement StrokeThickness(this PathElement el, double thickness) => el with { StrokeThickness = thickness };
    public static PathElement StrokeDashCap(this PathElement el, PenLineCap cap) => el with { StrokeDashCap = cap };
    public static PathElement StrokeStartLineCap(this PathElement el, PenLineCap cap) => el with { StrokeStartLineCap = cap };
    public static PathElement StrokeEndLineCap(this PathElement el, PenLineCap cap) => el with { StrokeEndLineCap = cap };
    public static PathElement StrokeLineJoin(this PathElement el, PenLineJoin join) => el with { StrokeLineJoin = join };
    public static PathElement StrokeDashOffset(this PathElement el, double offset) => el with { StrokeDashOffset = offset };
    public static PathElement StrokeMiterLimit(this PathElement el, double limit) => el with { StrokeMiterLimit = limit };
    public static PathElement StrokeDashArray(this PathElement el, params double[] dashes) => el with { StrokeDashArray = new(dashes) };
    public static PathElement FillRule(this PathElement el, FillRule rule) => el with { FillRule = rule };
    public static PathElement Data(this PathElement el, Geometry data) => el with { Data = data, PathDataString = null };
    public static PathElement Data(this PathElement el, string data) => el with { PathDataString = data, Data = null };
}
