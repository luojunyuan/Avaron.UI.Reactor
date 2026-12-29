using System.Globalization;

namespace Compatibility;

internal static class ReviewD3ColorFormat
{
    private static string Color(D3Color c) =>
        $"{c.R},{c.G},{c.B},{c.Opacity.ToString("R", CultureInfo.InvariantCulture)}:{c.ToHex()}:{c.ToRgb()}:{c}";

    internal static string[] Colors()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var color = new D3Color(128, 64, 32, 0.5);
            var values = new List<string>
            {
                "new:" + Color(color),
                "bright:" + Color(color.Brighter()) + "/" + Color(color.Brighter(3)),
                "dark:" + Color(color.Darker()) + "/" + Color(color.Darker(2)),
                "opacity:" + Color(new D3Color(1, 2, 3, -1)) + "/" + Color(new D3Color(1, 2, 3, 2))
            };
            foreach (var text in new[]
            {
                "#abc", "#1f77b4", "#1z3456", "rgb(12, 34, 56)", "rgba(128, 64, 32, 0.5)",
                "hsl(0, 100%, 50%)", "hsla(240, 100%, 50%, 0.25)", "SteelBlue", "transparent", "unknown"
            })
                values.Add(text + ":" + Color(D3Color.Parse(text)));
            return values.ToArray();
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    internal static string[] Format()
    {
        var values = new List<string>();
        foreach (var spec in new[] { ".2f", ".1%", ",.0f", ".3s", ".3g", ".2e", "d", "b", "o", "x", "X", "08.2f", "+.1f" })
        {
            var format = D3Format.Format(spec);
            values.Add(spec + ":" + format(-1234.5) + "/" + D3Format.FormatValue(0.125, spec));
        }
        values.Add("prefix:" + D3Format.FormatPrefix(".2f", 1000)(1250));
        values.Add("precision:" + string.Join(",", D3Format.PrecisionFixed(0.01),
            D3Format.PrecisionRound(0.1, 10.5), D3Format.PrecisionPrefix(0.01, 1000)));
        return values.ToArray();
    }
}
