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

        host.Mount(_ => TextBlock("editor-checks-complete"));
        await Settle();
    }

    private sealed record Row(int Count);

    private static async Task Settle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
}
