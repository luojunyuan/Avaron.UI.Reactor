using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Avaron.UI.Reactor.Charting.D3;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Charting;

/// <summary>Declarative D3 drawing primitives backed by WPF element records.</summary>
public static class D3Charts
{
    [ThreadStatic] private static bool _isDarkTheme;
    [ThreadStatic] private static bool _isForcedColors;
    [ThreadStatic] private static bool _isReducedMotion;
    [ThreadStatic] private static ForcedColorsTheme? _forcedColors;

    public static readonly IReadOnlyList<D3Color> Palette = D3Color.Category10;
    public static bool IsDarkTheme { get => _isDarkTheme; set => _isDarkTheme = value; }
    public static bool IsForcedColors { get => _isForcedColors; set => _isForcedColors = value; }
    public static bool IsReducedMotion { get => _isReducedMotion; set => _isReducedMotion = value; }
    public static ForcedColorsTheme? ForcedColors { get => _forcedColors; set => _forcedColors = value; }

    public static SolidColorBrush Brush(string color) => Brush(D3Color.Parse(color));
    public static SolidColorBrush Brush(string color, double opacity) => Brush(D3Color.Parse(color), opacity);
    public static SolidColorBrush Brush(D3Color color) =>
        new(Color.FromArgb((byte)Math.Clamp(color.Opacity * 255, 0, 255), color.R, color.G, color.B));
    public static SolidColorBrush Brush(D3Color color, double opacity) =>
        new(Color.FromArgb((byte)Math.Clamp(opacity * 255, 0, 255), color.R, color.G, color.B));
    public static SolidColorBrush Gray(byte value, byte alpha = 255) => new(Color.FromArgb(alpha, value, value, value));

    private static SolidColorBrush ForcedBrush(Color color) => new(color);
    public static SolidColorBrush ChartSeries(int index)
    {
        if (_isForcedColors)
        {
            var colors = (_forcedColors ?? ForcedColorsTheme.Default).SeriesColors;
            return ForcedBrush(colors[((index % colors.Length) + colors.Length) % colors.Length]);
        }
        return Brush(Palette[((index % Palette.Count) + Palette.Count) % Palette.Count]);
    }
    public static Accessibility.DashStyle ChartSeriesDash(int index) =>
        Accessibility.ChartPalette.DefaultDashCycle[((index % Accessibility.ChartPalette.DefaultDashCycle.Length) + Accessibility.ChartPalette.DefaultDashCycle.Length) % Accessibility.ChartPalette.DefaultDashCycle.Length];
    public static Accessibility.MarkerShape ChartSeriesMarker(int index) =>
        Accessibility.ChartPalette.DefaultMarkerCycle[((index % Accessibility.ChartPalette.DefaultMarkerCycle.Length) + Accessibility.ChartPalette.DefaultMarkerCycle.Length) % Accessibility.ChartPalette.DefaultMarkerCycle.Length];
    public static SolidColorBrush ChartForeground => _isForcedColors ? ForcedBrush((_forcedColors ?? ForcedColorsTheme.Default).Foreground) : (_isDarkTheme ? Gray(235) : Gray(40));
    public static SolidColorBrush ChartMutedForeground => _isForcedColors ? ForcedBrush((_forcedColors ?? ForcedColorsTheme.Default).Foreground) : (_isDarkTheme ? Gray(190) : Gray(90));
    public static SolidColorBrush ChartAxis => _isForcedColors ? ForcedBrush((_forcedColors ?? ForcedColorsTheme.Default).Foreground) : (_isDarkTheme ? Gray(190, 200) : Gray(100, 180));
    public static SolidColorBrush ChartGrid => _isForcedColors ? ForcedBrush((_forcedColors ?? ForcedColorsTheme.Default).Foreground) : (_isDarkTheme ? Gray(200, 50) : Gray(128, 50));
    public static SolidColorBrush ChartSurface => _isDarkTheme ? Gray(32) : Gray(255);
    public static SolidColorBrush ChartSurfaceAlpha(byte alpha) => _isDarkTheme ? Gray(32, alpha) : Gray(255, alpha);
    public static SolidColorBrush ChartSubtleFill => _isDarkTheme ? Gray(60) : Gray(225);
    public static SolidColorBrush ChartSubtleStroke => _isDarkTheme ? Gray(90) : Gray(185);
    public static SolidColorBrush ChartSelection => _isForcedColors ? ForcedBrush((_forcedColors ?? ForcedColorsTheme.Default).Highlight) : Brush("#4285f4");
    public static SolidColorBrush ChartSelectionText => _isForcedColors ? ForcedBrush((_forcedColors ?? ForcedColorsTheme.Default).HighlightText) : new(Colors.White);
    public static SolidColorBrush ChartDisabled => _isForcedColors ? ForcedBrush((_forcedColors ?? ForcedColorsTheme.Default).GrayText) : Gray(160);
    public static string Fmt(double value) => Math.Abs(value) >= 1e6 ? (value / 1e6).ToString("0.#", CultureInfo.InvariantCulture) + "M" : Math.Abs(value) >= 1e3 ? (value / 1e3).ToString("0.#", CultureInfo.InvariantCulture) + "k" : value == Math.Floor(value) ? value.ToString("F0", CultureInfo.InvariantCulture) : value.ToString("G4", CultureInfo.InvariantCulture);

    public static CanvasElement D3Canvas(double width, double height, params Element?[] children)
    {
        ChartingRuntime.Activate();
        return Canvas(children) with { Width = width, Height = height, Background = Brushes.Transparent };
    }
    public static RectangleElement D3Rect(double x, double y, double width, double height) =>
        Rectangle() with { CanvasLeft = x, CanvasTop = y, Modifiers = new ElementModifiers { Width = Math.Max(0, width), Height = Math.Max(0, height) } };
    public static EllipseElement D3Circle(double cx, double cy, double r) =>
        Ellipse() with { CanvasLeft = cx - r, CanvasTop = cy - r, Modifiers = new ElementModifiers { Width = Math.Max(0, r * 2), Height = Math.Max(0, r * 2) } };
    public static LineElement D3Line(double x1, double y1, double x2, double y2) => new() { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 };
    public static PathElement D3Path(string? pathData, Brush? stroke = null, Brush? fill = null, double strokeWidth = 1.5) => new() { PathDataString = pathData, Stroke = stroke, Fill = fill, StrokeThickness = strokeWidth };
    public static PathElement D3PathTranslated(string? pathData, double translateX, double translateY, Brush? stroke = null, Brush? fill = null, double strokeWidth = 1.5) => D3Path(pathData, stroke, fill, strokeWidth) with { RenderTransform = new TranslateTransform(translateX, translateY) };
    public static TextBlockElement Text(double x, double y, string text, double fontSize = 10, Brush? foreground = null) => new TextBlockElement(text, fontSize, Foreground: foreground ?? ChartMutedForeground) with { CanvasLeft = x, CanvasTop = y };
    public static TextBlockElement TextRight(double x, double y, string text, double width, double fontSize = 10, Brush? foreground = null) => new TextBlockElement(text, fontSize, Foreground: foreground ?? ChartMutedForeground, TextAlignment: TextAlignment.Right) with { CanvasLeft = x, CanvasTop = y, Modifiers = new ElementModifiers { Width = width } };
    public static TextBlockElement TextCenter(double x, double y, string text, double width, double fontSize = 10, Brush? foreground = null) => new TextBlockElement(text, fontSize, Foreground: foreground ?? ChartMutedForeground, TextAlignment: TextAlignment.Center) with { CanvasLeft = x, CanvasTop = y, Modifiers = new ElementModifiers { Width = width } };

    public static PathElement D3LinePath<T>(IReadOnlyList<T> data, Func<T, double> x, Func<T, double> y, Brush? stroke = null, double strokeWidth = 1.5, CurveFactory? curve = null, Func<T, int, bool>? defined = null)
    {
        var generator = LineGenerator.Create(x, y);
        if (curve is not null) generator.SetCurve(curve);
        if (defined is not null) generator.SetDefined(defined);
        return D3Path(generator.Generate(data), stroke, null, strokeWidth);
    }
    public static PathElement D3AreaPath<T>(IReadOnlyList<T> data, Func<T, double> x, Func<T, double> y0, Func<T, double> y1, Brush? fill = null, Brush? stroke = null, double strokeWidth = 1.5) =>
        D3Path(AreaGenerator.Create(x, y0, y1).Generate(data), stroke, fill, strokeWidth);
    public static PathElement D3ArcPath(double startAngle, double endAngle, double cx, double cy, double innerRadius = 0, double outerRadius = 100, double padAngle = 0, Brush? fill = null, Brush? stroke = null, double strokeWidth = 1.5) =>
        D3PathTranslated(new ArcGenerator().SetInnerRadius(innerRadius).SetOuterRadius(outerRadius).Generate(startAngle, endAngle, padAngle), cx, cy, stroke, fill, strokeWidth);
    public static Element[] D3Pie<T>(IReadOnlyList<T> data, Func<T, double> value, double cx, double cy, double outerRadius = 150, double innerRadius = 0, double padAngle = 0, bool sort = true, Brush? stroke = null, double strokeWidth = 1.5, IReadOnlyList<D3Color>? palette = null)
    {
        var arcs = PieGenerator.Generate(data, value, sort, padAngle);
        var generator = new ArcGenerator().SetInnerRadius(innerRadius).SetOuterRadius(outerRadius);
        var colors = palette is { Count: > 0 } ? palette : Palette;
        return arcs.Select((arc, i) => (Element)D3PathTranslated(generator.Generate(arc), cx, cy, stroke, Brush(colors[i % colors.Count]), strokeWidth)).ToArray();
    }
    public static PathElement D3Link(double x1, double y1, double x2, double y2, Brush? stroke = null, double strokeWidth = 1.5)
    {
        var path = new PathBuilder(3); var middle = (y1 + y2) / 2; path.MoveTo(x1, y1); path.BezierCurveTo(x1, middle, x2, middle, x2, y2); return D3Path(path.ToString(), stroke, null, strokeWidth);
    }
    public static Element[] D3Legend(double x, double y, IEnumerable<(string label, SolidColorBrush color)> items, double fontSize = 11) => items.SelectMany((item, i) => new Element[] { D3Rect(x, y + i * 22, 14, 14) with { Fill = item.color }, Text(x + 20, y + i * 22, item.label, fontSize) }).ToArray();
    public static Element[] D3Axes(LinearScale xs, LinearScale ys, double left, double top, double width, double height, int xTicks = 6, int yTicks = 5, Func<double, Element>? xTickLabel = null, Func<double, Element>? yTickLabel = null, Func<double, string>? xTickName = null, Func<double, string>? yTickName = null, bool xTickInteractive = false, bool yTickInteractive = false)
    {
        var result = new List<Element> { D3Line(left, top + height, left + width, top + height) with { Stroke = ChartAxis }, D3Line(left, top, left, top + height) with { Stroke = ChartAxis } };
        foreach (var tick in xs.Ticks(xTicks)) result.Add(xTickLabel?.Invoke(tick) is { } custom ? custom with { CanvasLeft = xs.Map(tick), CanvasTop = top + height + 4 } : Text(xs.Map(tick) - 12, top + height + 4, Fmt(tick), 10, ChartAxis));
        foreach (var tick in ys.Ticks(yTicks)) result.Add(yTickLabel?.Invoke(tick) is { } custom ? custom with { CanvasLeft = left - 6, CanvasTop = ys.Map(tick) } : TextRight(0, ys.Map(tick) - 7, Fmt(tick), left - 6, 10, ChartAxis));
        return result.ToArray();
    }
    public static Element[] D3Grid(LinearScale ys, double left, double width, int ticks = 5) => ys.Ticks(ticks).Select(t => (Element)(D3Line(left, ys.Map(t), left + width, ys.Map(t)) with { Stroke = ChartGrid })).ToArray();
}

/// <summary>High contrast colors used by chart helpers.</summary>
public sealed class ForcedColorsTheme
{
    public Color Foreground { get; init; } = Colors.White;
    public Color Background { get; init; } = Colors.Black;
    public Color Highlight { get; init; } = Colors.Magenta;
    public Color HighlightText { get; init; } = Colors.Black;
    public Color GrayText { get; init; } = Colors.Gray;
    public Color Hotlight { get; init; } = Colors.Yellow;
    public Color[] SeriesColors { get; init; } = [Colors.White, Colors.Cyan, Colors.Yellow, Colors.Green];
    public static ForcedColorsTheme Default { get; } = new();
    public static ForcedColorsTheme FromSystem() => new()
    {
        Foreground = SystemColors.WindowTextColor,
        Background = SystemColors.WindowColor,
        Highlight = SystemColors.HighlightColor,
        HighlightText = SystemColors.HighlightTextColor,
        GrayText = SystemColors.GrayTextColor,
        Hotlight = SystemColors.HotTrackColor,
        SeriesColors =
        [
            SystemColors.WindowTextColor,
            SystemColors.HighlightColor,
            SystemColors.HotTrackColor,
            SystemColors.GrayTextColor,
        ],
    };
}
