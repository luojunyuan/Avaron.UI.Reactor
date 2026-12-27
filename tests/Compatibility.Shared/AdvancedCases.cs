using System.Globalization;

namespace Compatibility;

// Both hosts compile these calls against their own Advanced implementation.
internal static class AdvancedCases
{
    internal static string[] Formatting()
    {
        var mask = new MaskEngine("000-00");
        var partial = mask.Apply("12", placeholder: '*');
        var full = mask.Apply("12345");
        var pipeline = new FormatterPipeline(InputFormatter.TrimWhitespace, InputFormatter.UpperCase,
            InputFormatter.MaxLength(4));
        var edited = pipeline.Format("  tests   ", cursorPos: 7);
        return [
            partial, mask.IsComplete(partial, '*').ToString(), full, mask.GetRawValue(full),
            mask.IsComplete(full).ToString(), mask.NextInputPosition(3).ToString(CultureInfo.InvariantCulture),
            mask.PreviousInputPosition(3).ToString(CultureInfo.InvariantCulture),
            edited.Output, edited.CursorPos.ToString(CultureInfo.InvariantCulture), pipeline.Parse(edited.Output)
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
