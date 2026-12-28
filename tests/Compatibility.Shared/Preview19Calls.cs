using System.Globalization;

namespace Compatibility;

internal static class Preview19Calls
{
    private static T Create<T>() where T : new() => new();

    public static string[] Run()
    {
        var events = new List<string>();
        var sync = new Command { Label = "sync", Execute = () => events.Add("sync") };
        var asyncCommand = new Command { Label = "async", ExecuteAsync = () =>
        {
            events.Add("async");
            return Task.CompletedTask;
        } };
        Action explicitAction = () => events.Add("override");
        SharedCommands.Invoke(cmd: sync);
        SharedCommands.Invoke(cmd: asyncCommand);
        ((Action)SharedCommands.EffectiveCallback(userCallback: explicitAction, cmd: sync)!)();
        var a = new TextBlockElement("a");
        var b = new TextBlockElement("b");
        var group = new GroupElement([a]);
        var copy = group with { Children = [b, a] };
        var stack = new StackElement(Orientation.Vertical, [a]) with { Children = copy.Children, Spacing = 7 };
        var frame = Create<FrameElement>();
        var run = new RichTextRun("text") { FontFamily = "Arial" };
        var number = new NumberBoxElement { NumberFormatter = null };
        var color = D3Color.Parse("#204080");
        var brush = ChartHelpers.Brush(c: color, opacity: 0.5).Color;
        var gray = ChartHelpers.Gray(v: 81).Color;
        var plain = ChartHelpers.Brush(c: color).Color;
        var first = ChartHelpers.ChartSeries(seriesIndex: 0).Color;
        Element same = group with { };
        return [
            string.Join(",", events),
            ReferenceEquals(SharedCommands.EffectiveCallback(userCallback: null, cmd: sync), sync.Execute).ToString(),
            $"{group.Children.Length}/{copy.Children.Length}/{stack.Children.Length}/{stack.Spacing}",
            ReferenceEquals(group.Children[0], a).ToString(), ReferenceEquals(stack.Children[0], b).ToString(),
            group.Equals(same).ToString(), group.Equals((Element)copy).ToString(),
            (frame.SourcePageType is null).ToString(), (number.NumberFormatter is null).ToString(),
            run.FontFamily!, (run with { FontFamily = null }).FontFamily ?? "clear",
            $"{brush.A}/{brush.R}/{brush.G}/{brush.B}", $"{gray.A}/{gray.R}", plain.A.ToString(CultureInfo.InvariantCulture),
            ChartHelpers.Fmt(v: 1200), $"{first.R}/{first.G}/{first.B}",
            ChartHelpers.ChartSeriesDash(seriesIndex: -1).ToString(),
            ChartHelpers.ChartSeriesMarker(seriesIndex: -1).ToString(),
            ((uint)MarkdownParserFlags.DialectGitHub).ToString(CultureInfo.InvariantCulture)
        ];
    }
}
