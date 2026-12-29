using System.Globalization;

namespace Compatibility;

// Values are captured independently from the two real host assemblies.
internal static class ReviewScaleFamilies
{
    private static string N(params double[] values) =>
        string.Join(",", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));

    private static string Extent((double x0, double x1) extent) => N(extent.x0, extent.x1);

    internal static string[] Observe()
    {
        var result = new List<string>();
        var power = new PowScale(2).SetDomain(-2, 2).SetRange(0, 8);
        result.Add("power-map:" + N(power.Exponent, power.Map(-1), power.Map(0), power.Map(1), power.Invert(2), power.Invert(6)));
        bool powerFluent = ReferenceEquals(power, power.SetExponent(0.5).SetClamp(true));
        result.Add("power-clamp:" + powerFluent + "/" + power.Clamped + "/" + N(power.Map(-4), power.Map(4), power.Map(double.NaN)));
        var powerCopy = power.Copy();
        powerCopy.Domain = [0.7, 11.001];
        powerCopy.Range = [2, 4];
        powerCopy.Exponent = 1;
        powerCopy.Clamped = false;
        result.Add("power-copy:" + ReferenceEquals(powerCopy, powerCopy.Nice()) + "/" +
            N(power.Domain) + "/" + N(powerCopy.Domain) + "/" + N(powerCopy.Ticks(4)));
        result.Add("power-sqrt:" + N(PowScale.Sqrt().Exponent, new PowScale().Exponent));

        var ordinal = new OrdinalScale<string>(new[] { "a", "b", "a" }, [10, 20]);
        result.Add("ordinal-grow:" + N(ordinal.Map("a"), ordinal.Map("b"), ordinal.Map("c"), ordinal.Map("d")) +
            "/" + string.Join(",", ordinal.Domain));
        bool ordinalFluent = ReferenceEquals(ordinal, ordinal.SetDomain("x", "y").SetRange(3, 6).SetUnknown(-1));
        ordinal.AllowImplicitGrowth = false;
        var ordinalCopy = ordinal.Copy();
        ordinalCopy.Unknown = double.NaN;
        result.Add("ordinal-settings:" + ordinalFluent + "/" + ordinal.AllowImplicitGrowth + "/" +
            ordinalCopy.AllowImplicitGrowth + "/" + N(ordinal.Unknown, ordinal.Map("z"), ordinalCopy.Map("z")) +
            "/" + string.Join(",", ordinal.Domain) + "/" + string.Join(",", ordinalCopy.Domain));
        ordinal.Domain = ["p", "p", "q"];
        ordinal.Range = [7, 8];
        result.Add("ordinal-factory:" + N(ordinal.Map("q"), OrdinalScale.Create(new[] { "a", "b" }, [2, 4]).Map("b")) +
            "/" + OrdinalScale.Create().Domain.Length);

        var band = BandScale.Create("a", "b", "a", "c");
        bool bandFluent = ReferenceEquals(band, band.SetRange(0, 120).SetPaddingInner(0.2)
            .SetPaddingOuter(0.1).SetAlign(0.5).SetRound(false));
        result.Add("band:" + bandFluent + "/" + N(band.Map("a"), band.Map("b"), band.Map("c"), band.Map("missing"),
            band.Bandwidth, band.Step, band.PaddingInner, band.PaddingOuter, band.Align));
        var bandCopy = band.Copy().SetPadding(0.4).SetRange(120, 0).SetRound(true);
        result.Add("band-copy:" + N(bandCopy.Map("a"), bandCopy.Map("b"), bandCopy.Map("c"), bandCopy.Bandwidth, bandCopy.Step) +
            "/" + N(band.Map("a"), band.Bandwidth) + "/" + BandScale.Create().Domain.Length);
        band.Domain = ["z", "y"];
        band.Range = [0, 100];
        band.Padding = 0.25;
        band.Align = 2;
        result.Add("band-properties:" + string.Join(",", band.Domain) + "/" +
            N(band.Range) + "/" + N(band.PaddingInner, band.PaddingOuter, band.Align, band.Step));

        var point = PointScale.Create("a", "b", "c");
        bool pointFluent = ReferenceEquals(point, point.SetRange(0, 100).SetPadding(1).SetAlign(0.25).SetDomain("a", "b", "c"));
        result.Add("point:" + pointFluent + "/" + N(point.Map("a"), point.Map("b"), point.Map("c"),
            point.Map("missing"), point.Step, point.Padding, point.Align));
        var pointCopy = point.Copy();
        pointCopy.Domain = ["q", "r"];
        pointCopy.Range = [100, 0];
        pointCopy.Padding = 0;
        pointCopy.Align = 1;
        result.Add("point-copy:" + N(pointCopy.Map("q"), pointCopy.Map("r"), point.Map("b")) +
            "/" + PointScale.Create().Domain.Length);

        var quantize = new QuantizeScale().SetDomain(0, 12).SetRange(1, 2, 3);
        result.Add("quantize:" + N(quantize.Domain) + "/" + N(quantize.Range) + "/" +
            N(quantize.Map(-1), quantize.Map(0), quantize.Map(4), quantize.Map(8), quantize.Map(12), quantize.Map(99), quantize.Map(double.NaN)) +
            "/" + N(quantize.Thresholds()) + "/" + Extent(quantize.InvertExtent(2)) + "/" + Extent(quantize.InvertExtent(9)));
        var quantizeCopy = quantize.Copy();
        quantizeCopy.Domain = [10, 10];
        quantizeCopy.Range = [4, 5];
        result.Add("quantize-copy:" + N(quantizeCopy.Map(10), quantizeCopy.Map(11), quantize.Map(8)));

        var quantile = new QuantileScale().SetDomain(8, 0, double.NaN, 4, 2, 6).SetRange(10, 20, 30);
        result.Add("quantile:" + N(quantile.Domain) + "/" + N(quantile.Range) + "/" + N(quantile.Quantiles()) +
            "/" + N(quantile.Map(0), quantile.Map(3), quantile.Map(8), quantile.Map(double.NaN)) +
            "/" + Extent(quantile.InvertExtent(20)) + "/" + Extent(quantile.InvertExtent(99)));
        var quantileCopy = quantile.Copy();
        quantileCopy.Domain = [1, 3];
        quantileCopy.Range = [4, 5];
        result.Add("quantile-copy:" + N(quantileCopy.Quantiles()) + "/" + N(quantileCopy.Map(2), quantile.Map(3)));

        var threshold = new ThresholdScale().SetDomain(2, 5).SetRange(10, 20, 30);
        result.Add("threshold:" + N(threshold.Domain) + "/" + N(threshold.Range) + "/" +
            N(threshold.Map(1), threshold.Map(2), threshold.Map(5), threshold.Map(double.NaN)) +
            "/" + Extent(threshold.InvertExtent(10)) + "/" + Extent(threshold.InvertExtent(30)) +
            "/" + Extent(threshold.InvertExtent(99)));
        var thresholdCopy = threshold.Copy();
        thresholdCopy.Domain = [9];
        thresholdCopy.Range = [1, 2];
        result.Add("threshold-copy:" + N(thresholdCopy.Map(5), thresholdCopy.Map(9), threshold.Map(5)));
        return result.ToArray();
    }
}
