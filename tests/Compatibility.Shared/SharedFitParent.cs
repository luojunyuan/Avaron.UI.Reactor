namespace Compatibility;

// Record final committed sizes only. Dispatcher scheduling and intermediate
// measure passes are intentionally outside this contract.
internal static class SharedFitParent
{
    private static readonly FitParentOptions[] Options =
    [
        new() { Debounce = TimeSpan.Zero, Throttle = TimeSpan.Zero },
        new() { Debounce = TimeSpan.FromMilliseconds(30), ScaleDuringResize = false },
        new() { Debounce = TimeSpan.Zero, Throttle = TimeSpan.FromMilliseconds(30) }
    ];
    private static readonly (double Width, double Height)[] Latest = new (double, double)[Options.Length];
    private static readonly List<string> Observations = [];
    private static int _callbacks;
    private static int _unmounts;

    public static Element Build(int step)
    {
        if (step >= 3) return Empty();
        var (width, height) = SizeAt(step);
        return HStack(0, Options.Select((options, index) =>
            Border(FitParent((w, h) =>
            {
                Latest[index] = (w, h);
                _callbacks++;
                return TextBlock("fit").OnUnmount(_ => _unmounts++);
            }, options)).Width(width).Height(height)).ToArray());
    }

    private static (int Width, int Height) SizeAt(int step) =>
        step switch { 0 => (56, 24), 1 => (72, 24), _ => (72, 32) };

    public static async Task ObserveAsync(IDriver ui, int step)
    {
        var (width, height) = SizeAt(step);
        for (int i = 0; i < 250 && Latest.Any(s => s != (width, height)); i++)
        {
            await Task.Delay(10);
            await ui.SettleAsync();
        }
        Observations.Add(string.Join("|", Latest.Select(size =>
            FormattableString.Invariant($"{size.Width}x{size.Height}"))));
    }

    public static async Task<string[]> FinishAsync(IDriver ui)
    {
        var before = _callbacks;
        await Task.Delay(90);
        await ui.SettleAsync();
        Observations.Add($"unmounted:{_unmounts}:late:{_callbacks - before}");
        return Observations.ToArray();
    }
}
