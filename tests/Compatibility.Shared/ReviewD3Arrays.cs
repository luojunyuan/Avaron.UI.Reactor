using System.Globalization;

namespace Compatibility;

internal static class ReviewD3Arrays
{
    private static string N(params double[] values) =>
        string.Join(",", values.Select(v => v.ToString("G12", CultureInfo.InvariantCulture)));

    private static string Point((double x, double y) p) => N(p.x, p.y);

    internal static string[] Arrays()
    {
        double[] data = [5, double.NaN, -2, 5, 1];
        var extent = D3Extent.Extent(data);
        var selected = D3Extent.Extent(new[] { "abc", "", "ab" }, s => s.Length);
        var groups = D3Group.Group(new[] { 5, 2, 7, 4, 3 }, n => n % 2);
        var index = D3Group.Index(new[] { 5, 2, 7, 4, 3 }, n => n % 2);
        var rollup = D3Group.Rollup(new[] { 5, 2, 7, 4, 3 }, n => n % 2, ns => ns.Sum());
        return
        [
            "extent:" + N(extent.min, extent.max, selected.min, selected.max, D3Extent.Extent(Array.Empty<double>()).min),
            "group:" + string.Join("/", groups.OrderBy(k => k.Key).Select(k => k.Key + ":" + string.Join(",", k.Value))),
            "index:" + string.Join(",", index.OrderBy(k => k.Key).Select(k => k.Value)),
            "rollup:" + string.Join(",", rollup.OrderBy(k => k.Key).Select(k => k.Value)),
            "range:" + N(D3Range.Range(4)) + "/" + N(D3Range.Range(4, -1, -2)) + "/" +
                N(D3Range.Range(0, 2, 0)) + "/" + N(D3Range.Range(2, 0)),
            "ticks:" + N(D3Ticks.Ticks(0, 1, 5)) + "/" + N(D3Ticks.Ticks(5, 0, 4)) + "/" +
                N(D3Ticks.Ticks(2, 2, 2)) + "/" + N(D3Ticks.Ticks(0, double.PositiveInfinity, 5)),
            "steps:" + N(D3Ticks.TickIncrement(0, 1, 5), D3Ticks.TickStep(0, 1, 5), D3Ticks.TickStep(5, 0, 4))
        ];
    }

    internal static string[] GeometryAndInterpolation()
    {
        (double x, double y)[] square = [(0, 0), (0, 4), (4, 4), (4, 0)];
        var centroid = D3Polygon.Centroid(square);
        var hull = D3Polygon.Hull(new (double, double)[] { (1, 1), (4, 4), (0, 0), (4, 0), (0, 4) })!;
        var a = D3Color.Parse("#ff0000");
        var b = D3Color.Parse("rgba(0, 0, 255, 0.5)");
        var rgb = D3InterpolateColor.Rgb(a, b);
        var css = D3InterpolateColor.Rgb("#ff0000", "#0000ff");
        var hsl = D3InterpolateColor.Hsl(a, b);
        var array = D3InterpolateColor.Array([0, 2], [4, 6, 8]);
        var date = D3InterpolateColor.Date(new DateTime(2000, 1, 1), new DateTime(2000, 1, 3));
        var number = D3Interpolate.Number(-2, 6);
        var round = D3Interpolate.Round(-2, 6);
        return
        [
            "polygon:" + N(D3Polygon.Area(square), D3Polygon.Length(square)) + "/" + Point(centroid) +
                "/" + D3Polygon.Contains(square, (2, 2)) + "/" + D3Polygon.Contains(square, (5, 2)),
            "degenerate:" + Point(D3Polygon.Centroid(new (double, double)[] { (0, 0), (2, 2), (4, 4) })) + "/" +
                Point(D3Polygon.Centroid(Array.Empty<(double, double)>())) + "/" +
                (D3Polygon.Hull(new (double, double)[] { (0, 0), (1, 1) }) is null),
            "hull:" + string.Join("/", hull.Select(Point)),
            "numeric:" + N(number(0), number(0.25), number(1), round(0.3), round(0.5)),
            "rgb:" + rgb(0).ToRgb() + "/" + rgb(0.5).ToRgb() + "/" + rgb(1).ToRgb() + "/" + css(0.5).ToRgb(),
            "hsl:" + hsl(0).ToRgb() + "/" + hsl(0.5).ToRgb() + "/" + hsl(1).ToRgb(),
            "array:" + N(array(0)) + "/" + N(array(0.5)) + "/" + N(array(1)),
            "date:" + date(0.5).ToString("O", CultureInfo.InvariantCulture)
        ];
    }
}
