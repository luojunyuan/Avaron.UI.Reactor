using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Controls;
using Avaron.UI.Reactor.Data;

namespace Compatibility;

internal static class EditorChecks
{
    private enum Choice
    {
        First,
        Second,
    }

    public static async Task RunAsync(ReactorHost host)
    {
        object? changed = null;

        var text = Editors.Text(placeholderText: "Name", maxLength: 10);
        host.Mount(_ => text("Ada", value => changed = value));
        await Settle();
        if (host.Content is not TextBox textBox || textBox.Text != "Ada" || textBox.MaxLength != 10)
            throw new Exception("Editors.Text did not mount or apply its initial value.");
        textBox.Text = "Grace";
        await Settle();
        if (!Equals(changed, "Grace"))
            throw new Exception("Editors.Text did not report a changed value.");
        host.Mount(_ => text(string.Empty, value => changed = value));
        await Settle();
        if (host.Content is not TextBox { Text: "" })
            throw new Exception("Editors.Text did not clear on an explicit empty value.");

        changed = null;
        host.Mount(_ => Editors.Int()(7, value => changed = value));
        await Settle();
        if (host.Content is not TextBox numberBox || numberBox.Text != "7")
            throw new Exception("Editors.Int did not mount its NumberBox adapter.");
        numberBox.Text = "42";
        await Settle();
        if (changed is not int { } intValue || intValue != 42)
            throw new Exception("Editors.Int did not preserve the declared numeric type.");

        changed = null;
        host.Mount(_ => Editors.CheckBox()(false, value => changed = value));
        await Settle();
        if (host.Content is not CheckBox checkBox)
            throw new Exception("Editors.CheckBox did not mount a WPF CheckBox.");
        checkBox.IsChecked = true;
        await Settle();
        if (changed is not true)
            throw new Exception("Editors.CheckBox did not report its checked state.");

        changed = null;
        host.Mount(_ => Editors.Combo(new[] { "one", "two" })("one", value => changed = value));
        await Settle();
        if (host.Content is not ComboBox comboBox || comboBox.SelectedIndex != 0)
            throw new Exception("Editors.Combo did not select its current choice.");
        comboBox.SelectedIndex = 1;
        await Settle();
        if (!Equals(changed, "two"))
            throw new Exception("Editors.Combo did not report the selected choice.");

        changed = null;
        host.Mount(_ => Editors.EnumCombo(typeof(Choice))(Choice.First, value => changed = value));
        await Settle();
        if (host.Content is not ComboBox enumCombo || enumCombo.Items.Count != 2)
            throw new Exception("Editors.EnumCombo did not expose enum names.");
        enumCombo.SelectedIndex = 1;
        await Settle();
        if (changed is not Choice.Second)
            throw new Exception("Editors.EnumCombo did not convert back to the enum type.");

        changed = null;
        host.Mount(_ => Editors.Color()(Colors.Red, value => changed = value));
        await Settle();
        if (host.Content is not TextBox colorBox || colorBox.Text != "#FF0000")
            throw new Exception("Editors.Color did not mount the WPF hexadecimal adapter.");
        colorBox.Text = "#00FF00";
        await Settle();
        if (changed is not Color { R: 0, G: 255, B: 0 })
            throw new Exception("Editors.Color did not parse a changed hexadecimal color.");

        var registry = new TypeRegistry();
        if (registry.ResolveEditor(typeof(bool), EditorTier.Standard) is null ||
            registry.ResolveEditor(typeof(bool), EditorTier.Compact) is null ||
            registry.GetCellRenderer(typeof(DateTime)) is null)
            throw new Exception("TypeRegistry did not resolve built-in editor and renderer fallbacks.");

        var numberColumn = TypedColumns.NumberColumn<Row>(nameof(Row.Count), row => row.Count).Build();
        if (numberColumn.Editor is null || numberColumn.CellRenderer is null)
            throw new Exception("TypedColumns.NumberColumn did not wire editor and cell renderer.");

        host.Mount(_ => CellRenderers.CheckMark()(true));
        await Settle();
        if (host.Content is not TextBlock { Text: "\u2713" })
            throw new Exception("CellRenderers.CheckMark did not mount its read-mode indicator.");
        host.Mount(_ => CellRenderers.Text()(null!));
        await Settle();
        if (host.Content is not TextBlock { Text: "" })
            throw new Exception("CellRenderers.Text did not clear a null value.");

        await CheckNativeDataGrid(host);

        host.Mount(_ => TextBlock("editor-checks-complete"));
        await Settle();
    }

    private sealed record Row(int Count);

    private sealed record EditRow(int Id, string Name);

    private static async Task CheckNativeDataGrid(ReactorHost host)
    {
        var original = new EditRow(1, "before");
        var source = new Avaron.UI.Reactor.Data.Providers.ListDataSource<EditRow>(
            [original], row => row.Id);
        EditRow? committed = null;
        var descriptor = new FieldDescriptor
        {
            Name = nameof(EditRow.Name),
            DisplayName = "Name",
            FieldType = typeof(string),
            GetValue = value => ((EditRow)value).Name,
            SetValue = (owner, value) => ((EditRow)owner) with { Name = value?.ToString() ?? string.Empty },
            Editor = Editors.Text(),
            CellRenderer = CellRenderers.Text(),
        };

        host.Mount(_ => Avaron.UI.Reactor.Factories.DataGrid(
            source, [descriptor], editable: true,
            onRowChanged: (_, row) =>
            {
                committed = row;
                return Task.CompletedTask;
            }));
        await Settle();
        if (host.Content is not System.Windows.Controls.DataGrid grid || grid.Columns.Count != 1)
            throw new Exception("DataGrid did not mount the custom editor column.");
        if (Find<TextBlock>(grid).All(text => text.Text != "before"))
            throw new Exception("DataGrid did not mount the custom CellRenderer visual.");

        grid.SelectedIndex = 0;
        grid.CurrentCell = new DataGridCellInfo(grid.Items[0], grid.Columns[0]);
        if (!grid.BeginEdit())
            throw new Exception("DataGrid did not enter the custom editor template.");
        await Settle();
        var editor = Find<TextBox>(grid).SingleOrDefault()
            ?? throw new Exception("DataGrid did not mount the custom Editor visual.");
        editor.Text = "committed";
        await Settle();
        grid.CommitEdit(DataGridEditingUnit.Cell, true);
        grid.CommitEdit(DataGridEditingUnit.Row, true);
        await Settle();
        if (grid.Items[0] is not EditRow { Name: "committed" } || committed?.Name != "committed")
            throw new Exception($"DataGrid custom editor did not commit its value (item={grid.Items[0]}, callback={committed}).");

        grid.CurrentCell = new DataGridCellInfo(grid.Items[0], grid.Columns[0]);
        if (!grid.BeginEdit())
            throw new Exception("DataGrid did not re-enter the custom editor template.");
        await Settle();
        editor = Find<TextBox>(grid).SingleOrDefault()
            ?? throw new Exception("DataGrid did not remount the custom Editor visual.");
        editor.Text = "cancelled";
        await Settle();
        grid.CancelEdit(DataGridEditingUnit.Cell);
        grid.CancelEdit(DataGridEditingUnit.Row);
        await Settle();
        if (grid.Items[0] is not EditRow { Name: "committed" })
            throw new Exception("DataGrid cancel did not restore the committed value.");

        host.Mount(_ => TextBlock("grid-unmounted"));
        await Settle();
        if (host.Content is not TextBlock { Text: "grid-unmounted" })
            throw new Exception("DataGrid did not clear its custom editor tree on unmount.");
    }

    private static IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
    {
        if (node is T match)
        {
            yield return match;
            yield break;
        }
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Find<T>(VisualTreeHelper.GetChild(node, i)))
                yield return child;
    }

    private static async Task Settle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
}
