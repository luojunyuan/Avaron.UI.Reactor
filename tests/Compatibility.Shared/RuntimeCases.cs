namespace Compatibility;

internal static class RuntimeCases
{
    public static string[] MergeModifiers()
    {
        var a = new ElementModifiers
        {
            Layout = new LayoutModifiers { Width = 25, Height = 42, IsVisible = true },
            Visual = new VisualModifiers { Opacity = .8, Rotation = 25 },
            AutomationName = "source",
            IsEnabled = true
        };
        var b = new ElementModifiers { Width = 0, IsVisible = false, Rotation = 0, IsEnabled = false };
        var c = a.Merge(b);
        return [
            FormattableString.Invariant($"{a.Width}:{a.Height}:{a.IsVisible}:{a.Rotation}:{a.IsEnabled}"),
            FormattableString.Invariant($"{c.Width}:{c.Height}:{c.IsVisible}:{c.Rotation}:{c.IsEnabled}"),
            FormattableString.Invariant($"{c.AutomationName}:{c.Visual?.Opacity}:{b.Visual?.Opacity.HasValue == true}"),
            FormattableString.Invariant($"{c.Margin.HasValue}:{c.Layout?.MinHeight.HasValue == true}")
        ];
    }

    public static string[] AttachedState()
    {
        var context = new Context<int>(10);
        var a = Button("a").Grid(row: 1, column: 2, rowSpan: 3, columnSpan: 4)
            .Canvas(10, 20, .25, .75).WrapGridRowSpan(3).Provide(context, 12);
        var b = a.CenterAt(40, 60).WrapGridColumnSpan(4).Width(42).Provide(context, 15);
        var grid = (GridAttached)b.Attached![typeof(GridAttached)];
        var first = (CanvasAttached)a.Attached![typeof(CanvasAttached)];
        var next = (CanvasAttached)b.Attached![typeof(CanvasAttached)];
        var oldSpan = (WrapGridAttached)a.Attached![typeof(WrapGridAttached)];
        var span = (WrapGridAttached)b.Attached![typeof(WrapGridAttached)];
        return [
            $"{grid.Row}:{grid.Column}:{grid.RowSpan}:{grid.ColumnSpan}",
            FormattableString.Invariant($"{first.Left}:{first.Top}:{first.AnchorX}:{first.AnchorY}"),
            FormattableString.Invariant($"{next.Left}:{next.Top}:{next.AnchorX}:{next.AnchorY}"),
            $"{oldSpan.RowSpan}:{oldSpan.ColumnSpan}:{span.RowSpan}:{span.ColumnSpan}",
            $"{context.DefaultValue}:{a.ContextValues![context]}:{b.ContextValues![context]}"
        ];
    }

    public static string[] ControlState()
    {
        var a = TextBox(placeholderText: "hint").Header("title").MaxLength(12).AcceptsReturn().IsReadOnly(false);
        var b = a with { SelectionStart = 2, SelectionLength = 3 };
        var slider = Slider().Header("volume").StepFrequency(2).TickFrequency(6).ThumbToolTip(false);
        var progress = new ProgressElement { Minimum = -2, Maximum = 3, ShowPaused = true };
        var copy = progress with { Value = 0, ShowPaused = false, ShowError = true };
        return [
            $"{a.Value.HasValue}:{a.Header}:{a.MaxLength}:{a.AcceptsReturn}:{a.IsReadOnly}:{a.SelectionStart.HasValue}",
            $"{b.PlaceholderText}:{b.SelectionStart}:{b.SelectionLength}",
            FormattableString.Invariant($"{slider.Header}:{slider.StepFrequency}:{slider.TickFrequency}:{slider.IsThumbToolTipEnabled}"),
            FormattableString.Invariant($"{progress.Minimum}:{progress.Maximum}:{progress.ShowPaused}:{progress.IsIndeterminate}"),
            FormattableString.Invariant($"{copy.Value}:{copy.ShowPaused}:{copy.ShowError}:{copy.IsIndeterminate}")
        ];
    }

    public static async Task<string[]> DragFormats()
    {
        int calls = 0;
        var data = DragData.Typed(42).WithText(() => { calls++; return "中文"; }).WithHtml("<b>x</b>");
        var before = calls;
        var text = await data.GetTextAsync();
        var again = await data.GetTextAsync();
        return [
            $"{before}:{text}:{again}:{calls}",
            $"{data.TryGetTypedPayload<int>(out var number)}:{number}:{data.TryGetTypedPayload<string>(out _)}",
            $"{data.TryGetHtml(out var html)}:{html}:{data.TryGetRtf(out _)}",
            DragOperationNegotiation.Negotiate(DragOperations.All, DragOperations.Copy | DragOperations.Move).ToString(),
            DragOperationNegotiation.Negotiate(DragOperations.Copy, DragOperations.Link).ToString()
        ];
    }
}
