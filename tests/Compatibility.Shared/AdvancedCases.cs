using System.Globalization;

namespace Compatibility;

// Both hosts compile these calls against their own Advanced implementation.
internal static class AdvancedCases
{
    private sealed record Row(int Id, string Caption);

    internal static async Task<string[]> GridAsync()
    {
        var rows = Enumerable.Range(0, 23).Select(i => new Row(i, $"item-{i}")).ToArray();
        var source = new GridData.Providers.ListDataSource<Row>(rows, row => row.Id);
        var columns = new GridData.FieldDescriptor[]
        {
            new()
            {
                Name = "Caption", FieldType = typeof(string),
                GetValue = row => ((Row)row).Caption,
                SetValue = (row, value) => ((Row)row) with { Caption = (string)value! }
            }
        };
        var state = new GridControls.DataGridState<Row>(source, columns,
            GridControls.SelectionMode.Multiple, blockSize: 5);
        await state.LoadDataAsync();
        var page = FormattableString.Invariant($"{state.TotalCount}/{state.LoadedItems.Count}");
        state.SelectRange((GridData.RowKey)1, (GridData.RowKey)3,
            rows.Take(5).Select(r => (GridData.RowKey)r.Id).ToArray());
        var selected = state.SelectedKeys.Count.ToString(CultureInfo.InvariantCulture);

        if (!state.BeginEdit(rowIndex: 1, colIndex: 0))
            throw new InvalidOperationException("Failed to start the grid edit");
        state.UpdateEditingValue("updated");
        var commit = state.CommitEdit() ?? throw new InvalidOperationException("Failed to commit the grid edit");
        var edited = state.GetItemAt(1)!.Caption;
        state.BeginAsyncCommit(commit.Item1, rows[1]);
        state.FailAsyncCommit(commit.Item1, "denied");
        return [page, selected, edited, state.GetItemAt(1)!.Caption, state.GetCommitError(commit.Item1) ?? "none"];
    }

    internal static string[] Formatting()
    {
        var mask = new MaskEngine("000-00");
        var partial = mask.Apply("12", placeholder: '*');
        var full = mask.Apply("12345");
        var optional = new MaskEngine("-9A0-");
        var skipped = optional.Apply("B3");
        var pipeline = new FormatterPipeline(InputFormatter.TrimWhitespace, InputFormatter.UpperCase,
            InputFormatter.MaxLength(4));
        var edited = pipeline.Format("  tests   ", cursorPos: 7);
        // The outer parentheses must be removed before the inner brackets.
        var nested = new FormatterPipeline(
            InputFormatter.Custom(s => $"[{s}]", s => s.Trim('[', ']')),
            InputFormatter.Custom(s => $"({s})", s => s.Trim('(', ')')));
        var wrapped = nested.Format("x", cursorPos: 1);
        return [
            partial, mask.IsComplete(partial, '*').ToString(), full, mask.GetRawValue(full),
            mask.IsComplete(full).ToString(), mask.NextInputPosition(3).ToString(CultureInfo.InvariantCulture),
            mask.PreviousInputPosition(3).ToString(CultureInfo.InvariantCulture),
            edited.Output, edited.CursorPos.ToString(CultureInfo.InvariantCulture), pipeline.Parse(edited.Output),
            mask.GetRawValue(partial, '*'), skipped, optional.IsComplete(skipped).ToString(),
            optional.NextInputPosition(4).ToString(CultureInfo.InvariantCulture),
            optional.PreviousInputPosition(0).ToString(CultureInfo.InvariantCulture),
            wrapped.Output, nested.Parse(wrapped.Output)
        ];
    }

    internal static string[] RenderMarkdown()
    {
        var events = new List<string>();
        _ = Markdown("## Title\n\n---\n\n```cs\n42\n```", new MarkdownOptions
        {
            Heading = (level, content) => { events.Add($"h{level}"); return content; },
            ThematicBreak = () => { events.Add("rule"); return TextBlock("—"); },
            CodeBlock = (text, language) =>
            {
                events.Add($"{language}={text.TrimEnd('\r', '\n')}");
                return TextBlock(text);
            }
        });
        _ = Markdown("文", new MarkdownOptions { MaxInputBytes = 3 });
        try { _ = Markdown("文", new MarkdownOptions { MaxInputBytes = 2 }); }
        catch (ArgumentException ex) { events.Add($"limit:{ex.ParamName}"); }
        return events.ToArray();
    }

    internal static string[] Docking()
    {
        var tabs = new DockTabGroup((DockableContent[])[
            new Document { Key = "alpha", Title = "Notes" },
            new Document { Key = "beta", Title = "草稿", PersistenceState = "line=4" }
        ], SelectedIndex: 1);
        var layout = DockLayoutSerializer.Load(DockLayoutSerializer.Save(tabs, activeKey: "beta"));
        if (!layout.Success || layout.Root is not DockTabGroup restored)
            throw new InvalidOperationException(layout.FailureReason ?? "Lost the tab group");
        var selected = restored.Documents[restored.SelectedIndex];

        return [
            string.Join(",", restored.Documents.Select(d => d.Key)),
            selected.Title, selected.PersistenceState ?? "none", layout.ActiveKey ?? "none",
            DockLayoutSerializer.Load("{").Success.ToString(),
            DockLayoutSerializer.Load(null).Success.ToString()
        ];
    }

    internal static string[] Scaling()
    {
        var scale = new LinearScale([0, 4], [8, 0]);
        var copy = scale.Copy().SetClamp(true).SetUnknown(-1);
        double[] values = [
            scale.Map(1), scale.Invert(2), scale.Map(-2), copy.Map(-2), copy.Invert(-8),
            copy.Map(double.NaN), scale.Map(6)
        ];
        return values.Select(x => x.ToString("G", CultureInfo.InvariantCulture)).ToArray();
    }
}
