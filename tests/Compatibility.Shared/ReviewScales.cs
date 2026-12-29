using System.Globalization;

namespace Compatibility;

internal static class ReviewScales
{
    private static string Numbers(params double[] values) =>
        string.Join(",", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));

    internal static string[] Observe()
    {
        var results = new List<string>();
        var linear = new LinearScale();
        results.Add("linear-default:" + Numbers(linear.Domain) + "/" + Numbers(linear.Range) +
            "/" + linear.Clamped + "/" + (linear.Unknown?.ToString(CultureInfo.InvariantCulture) ?? "null"));
        double[] domain = [1, 3], range = [10, 20];
        linear = new LinearScale(domain, range);
        domain[0] = 99;
        range[0] = 99;
        var read = linear.Domain;
        read[0] = 88;
        results.Add("linear-copy-input:" + Numbers(linear.Domain) + "/" + Numbers(linear.Range));
        results.Add("linear-map:" + Numbers([linear.Map(2), linear.Invert(15), linear.Map(4)]));
        linear.Domain = [0, 4];
        linear.Range = [0, 8];
        linear.Clamped = true;
        linear.Unknown = -7;
        results.Add("linear-properties:" + Numbers([linear.Map(5), linear.Invert(10), linear.Map(double.NaN)]) +
            "/" + linear.Clamped + "/" + linear.Unknown);
        var linearCopy = linear.Copy();
        bool fluent = ReferenceEquals(linearCopy, linearCopy.SetDomain(0, 2).SetRange(0, 4).SetClamp(false).SetUnknown(null));
        results.Add("linear-fluent:" + fluent + "/" + Numbers([linearCopy.Map(5), linear.Map(5)]) +
            "/" + double.IsNaN(linearCopy.Map(double.NaN)) + "/" + linear.Map(double.NaN).ToString(CultureInfo.InvariantCulture));
        var nice = new LinearScale([0.7, 11.001], [0, 1]);
        results.Add("linear-nice:" + ReferenceEquals(nice, nice.Nice()) + "/" + Numbers(nice.Domain) + "/" + Numbers(nice.Ticks()));
        var piecewise = new LinearScale([3, 2, 0], [30, 20, 0]);
        results.Add("linear-piecewise:" + Numbers([piecewise.Map(1), piecewise.Map(2.5), piecewise.Invert(10)]));

        var log = new LogScale();
        results.Add("log-default:" + Numbers(log.Domain) + "/" + Numbers(log.Range) + "/" +
            log.Base.ToString(CultureInfo.InvariantCulture) + "/" + log.Clamped);
        domain = [1, 8];
        range = [0, 3];
        log = new LogScale(domain, range);
        domain[0] = 99;
        range[0] = 99;
        read = log.Range;
        read[0] = 88;
        results.Add("log-copy-input:" + Numbers(log.Domain) + "/" + Numbers(log.Range));
        bool logFluent = ReferenceEquals(log, log.SetBase(2).SetDomain(1, 8).SetRange(0, 3).SetClamp(true));
        results.Add("log-fluent:" + logFluent + "/" + Numbers([log.Base, log.Map(4), log.Invert(2), log.Map(16), log.Invert(4)]) +
            "/" + log.Clamped + "/" + double.IsNaN(log.Map(0)));
        var logCopy = log.Copy();
        logCopy.Base = 10;
        logCopy.Domain = [3, 80];
        logCopy.Range = [1, 2];
        logCopy.Clamped = false;
        results.Add("log-independent:" + Numbers(log.Domain) + "/" + Numbers(log.Range) + "/" +
            log.Base.ToString(CultureInfo.InvariantCulture) + "/" + log.Clamped);
        results.Add("log-nice:" + ReferenceEquals(logCopy, logCopy.Nice()) + "/" + Numbers(logCopy.Domain));
        results.Add("log-ticks:" + Numbers(log.Ticks(4)) + "/" + Numbers(logCopy.Ticks(4)));
        results.Add("log-invalid:" + Numbers(new LogScale([0, 10], [0, 1]).Ticks()));
        return results.ToArray();
    }
}
