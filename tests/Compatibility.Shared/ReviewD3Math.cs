using System.Globalization;

namespace Compatibility;

internal static class ReviewD3Math
{
    // Keep twelve significant digits for transcendental results across CPUs.
    private static string N(params double[] values) =>
        string.Join(",", values.Select(v => v.ToString("G12", CultureInfo.InvariantCulture)));

    internal static string[] Ease()
    {
        (string Name, Func<double, double> Run)[] functions =
        [
            ("Linear", D3Ease.Linear), ("Quad", D3Ease.Quad), ("QuadIn", D3Ease.QuadIn), ("QuadOut", D3Ease.QuadOut),
            ("Cubic", D3Ease.Cubic), ("CubicIn", D3Ease.CubicIn), ("CubicOut", D3Ease.CubicOut),
            ("Sin", D3Ease.Sin), ("SinIn", D3Ease.SinIn), ("SinOut", D3Ease.SinOut),
            ("Exp", D3Ease.Exp), ("ExpIn", D3Ease.ExpIn), ("ExpOut", D3Ease.ExpOut),
            ("Circle", D3Ease.Circle), ("CircleIn", D3Ease.CircleIn), ("CircleOut", D3Ease.CircleOut),
            ("Bounce", D3Ease.Bounce), ("BounceIn", D3Ease.BounceIn), ("BounceOut", D3Ease.BounceOut),
            ("Poly", D3Ease.Poly()), ("PolyIn", D3Ease.PolyIn()), ("PolyOut", D3Ease.PolyOut()),
            ("Back", D3Ease.Back()), ("BackIn", D3Ease.BackIn()), ("BackOut", D3Ease.BackOut()),
            ("Elastic", D3Ease.Elastic()), ("ElasticIn", D3Ease.ElasticIn()), ("ElasticOut", D3Ease.ElasticOut()),
            ("Poly-custom", D3Ease.Poly(2)), ("PolyIn-custom", D3Ease.PolyIn(2)), ("PolyOut-custom", D3Ease.PolyOut(2)),
            ("Back-custom", D3Ease.Back(2)), ("BackIn-custom", D3Ease.BackIn(2)), ("BackOut-custom", D3Ease.BackOut(2)),
            ("Elastic-custom", D3Ease.Elastic(2, 0.5)), ("ElasticIn-custom", D3Ease.ElasticIn(2, 0.5)),
            ("ElasticOut-custom", D3Ease.ElasticOut(2, 0.5))
        ];
        double[] samples = [0, 0.125, 0.3, 0.5, 0.75, 1];
        return functions.Select(f => f.Name + ":" + N(samples.Select(f.Run).ToArray())).ToArray();
    }

    internal static string[] Statistics()
    {
        double[] data = [5, double.NaN, 1, 3, 7];
        int[] items = [5, -1, 1, 3, 7];
        static double Value(int x) => x < 0 ? double.NaN : x;
        return
        [
            "min:" + N(D3Statistics.Min(data), D3Statistics.Min(items, Value), D3Statistics.Min(Array.Empty<double>())),
            "max:" + N(D3Statistics.Max(data), D3Statistics.Max(items, Value), D3Statistics.Max(Array.Empty<double>())),
            "sum:" + N(D3Statistics.Sum(data), D3Statistics.Sum(items, Value), D3Statistics.Sum(Array.Empty<double>())),
            "mean:" + N(D3Statistics.Mean(data), D3Statistics.Mean(items, Value), D3Statistics.Mean(Array.Empty<double>())),
            "median:" + N(D3Statistics.Median(data), D3Statistics.Median(items, Value)),
            "quantile:" + N(D3Statistics.Quantile(data, 0.25), D3Statistics.Quantile(data, 0),
                D3Statistics.Quantile(data, 1), D3Statistics.Quantile(data, double.NaN)),
            "sorted:" + N(D3Statistics.QuantileSorted([1, 3, 5, 7], 0.25),
                D3Statistics.QuantileSorted([], 0.5), D3Statistics.QuantileSorted([2], 0.5)),
            "variance:" + N(D3Statistics.Variance(data), D3Statistics.Variance(new[] { 1d }), D3Statistics.Deviation(data)),
            "cumsum:" + N(D3Statistics.CumSum(data))
        ];
    }

    internal static string[] Bisect()
    {
        double[] data = [1, 2, 2, 4, 8];
        return
        [
            "left:" + string.Join(",", new[] { 0d, 2, 3, 9, double.NaN }.Select(x => D3Bisect.BisectLeft(data, x))),
            "right:" + string.Join(",", new[] { 0d, 2, 3, 9, double.NaN }.Select(x => D3Bisect.BisectRight(data, x))),
            "center:" + string.Join(",", new[] { 0d, 2, 3, 7, 9 }.Select(x => D3Bisect.BisectCenter(data, x))),
            "bounds:" + string.Join(",", D3Bisect.BisectLeft(data, 2, 2, 4), D3Bisect.BisectRight(data, 2, 2, 4),
                D3Bisect.BisectCenter([], 2))
        ];
    }
}
