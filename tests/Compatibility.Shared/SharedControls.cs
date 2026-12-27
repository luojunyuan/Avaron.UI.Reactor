using System.Globalization;

namespace Compatibility;

internal static class SharedControls
{
    internal static readonly List<string> Values = [];
    internal static readonly List<string> Events = [];
    private static CheckBox? check;
    private static Slider? slider;
    private static TextBlock? label;
    private static int mounts;

    internal static Element Build(int step)
    {
        var controlled = step == 2;
        var box = CheckBox(isChecked: controlled ? Optional<bool?>.Of(false) : default,
            onIsCheckedChanged: current => Events.Add($"check:{step}:{current}"), label: "Check")
            .OnMount(c => { mounts++; check = (CheckBox)c; });
        var range = Slider(value: controlled ? Optional<double>.Of(2) : default, min: 0, max: 10,
            onValueChanged: v => Events.Add($"slide:{step}:{v.ToString(CultureInfo.InvariantCulture)}"))
            .OnMount(c => { mounts++; slider = (Slider)c; });
        TextBlockElement styled = Body("Ready").Width(72).Height(24).Margin(3, 4)
            .Bold().FontSize(16).Opacity(0.5).AutomationId("label")
            .OnMount(c => label = (TextBlock)c);

        return VStack(0, Group(box, range), If(true, () => styled, () => throw new Exception("Eager branch")),
            When(false, () => throw new Exception("Eager branch")), Empty());
    }

    internal static void Edit()
    {
        check!.IsChecked = true;
        slider!.Value = 7;
    }

    internal static void Capture() => Values.Add(FormattableString.Invariant($"{check!.IsChecked}:{slider!.Value}:{mounts}"));

    internal static string[] Layout()
    {
        var text = label ?? throw new Exception("No label mounted.");
        var grid = Grid(columns: [GridSize.Auto, GridSize.Star(2)], rows: [GridSize.Px(30)],
            children: [TextBlock("one").Grid(column: 1)]);
        var stack = HStack(Empty(), null, Group(Caption("a"), BodyStrong("b")), Expr(() => BodyLarge("c")));
        return [
            FormattableString.Invariant($"{text.Width},{text.Height},{text.Margin.Left},{text.Margin.Top},{text.FontSize},{text.Opacity}"),
            FormattableString.Invariant($"{stack.Spacing}:{stack.Children.Count()}:{grid.Children.Count()}"),
            GridSize.Parse("2*").ToString(), GridSize.Px(30).ToString(), GridSize.Auto.ToString()
        ];
    }

    internal static string[] ThemeResources() =>
    [
        Theme.Accent.ResourceKey,
        Theme.AccentSecondary.ResourceKey,
        Theme.AccentTertiary.ResourceKey,
        Theme.AccentDisabled.ResourceKey,
        Theme.PrimaryText.ResourceKey,
        Theme.SecondaryText.ResourceKey,
        Theme.TertiaryText.ResourceKey,
        Theme.DisabledText.ResourceKey,
        Theme.AccentText.ResourceKey,
        Theme.SolidBackground.ResourceKey,
        Theme.CardBackground.ResourceKey,
        Theme.SmokeFill.ResourceKey,
        Theme.SubtleFill.ResourceKey,
        Theme.LayerFill.ResourceKey,
        Theme.ControlFill.ResourceKey,
        Theme.ControlFillSecondary.ResourceKey,
        Theme.ControlFillTertiary.ResourceKey,
        Theme.ControlFillDisabled.ResourceKey,
        Theme.ControlFillInputActive.ResourceKey,
        Theme.CardStroke.ResourceKey,
        Theme.SurfaceStroke.ResourceKey,
        Theme.DividerStroke.ResourceKey,
        Theme.ControlStroke.ResourceKey,
        Theme.ControlStrokeSecondary.ResourceKey,
        Theme.SystemAttention.ResourceKey,
        Theme.SystemSuccess.ResourceKey,
        Theme.SystemCaution.ResourceKey,
        Theme.SystemCritical.ResourceKey,
        Theme.SystemNeutral.ResourceKey,
        Theme.SystemSolidNeutral.ResourceKey,
        Theme.SystemAttentionBackground.ResourceKey,
        Theme.SystemSuccessBackground.ResourceKey,
        Theme.SystemCautionBackground.ResourceKey,
        Theme.SystemCriticalBackground.ResourceKey,
        Theme.SystemNeutralBackground.ResourceKey,
        Theme.SystemSolidAttention.ResourceKey,
    ];
}
