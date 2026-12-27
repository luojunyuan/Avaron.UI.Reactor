using Avaron.UI.Reactor.Data;

namespace Avaron.UI.Reactor.Controls;

/// <summary>
/// Convenience column builders that pair each editor with its read-mode cell
/// renderer. The resulting descriptor can be used by both the WPF DataGrid and
/// the headless DataGrid state.
/// </summary>
public static class TypedColumns
{
    public static ColumnBuilder<T> NumberColumn<T>(
        string name, Func<T, object?> accessor,
        double? min = null, double? max = null, double smallChange = 1,
        string? displayName = null, string? format = null,
        double? width = null, PinPosition pin = PinPosition.None)
    {
        var builder = Avaron.UI.Reactor.Factories.Column(name, accessor,
            editable: true, displayName: displayName, format: format, width: width, pin: pin);
        return builder.WithEditor(Editors.Number(((FieldDescriptor)builder).FieldType, min, max, smallChange))
            .CellRenderer(CellRenderers.Number(format));
    }

    public static ColumnBuilder<T> CheckBoxColumn<T>(
        string name, Func<T, object?> accessor,
        string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Avaron.UI.Reactor.Factories.Column(name, accessor,
                editable: true, displayName: displayName, width: width, pin: pin)
            .WithEditor(Editors.CheckBox()).CellRenderer(CellRenderers.CheckMark());

    public static ColumnBuilder<T> ToggleSwitchColumn<T>(
        string name, Func<T, object?> accessor,
        string? onContent = null, string? offContent = null,
        string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Avaron.UI.Reactor.Factories.Column(name, accessor,
                editable: true, displayName: displayName, width: width, pin: pin)
            .WithEditor(Editors.Toggle(onContent, offContent))
            .CellRenderer(CellRenderers.ToggleIndicator());

    public static ColumnBuilder<T> DateColumn<T>(
        string name, Func<T, object?> accessor,
        string format = "d", string? displayName = null,
        double? width = null, PinPosition pin = PinPosition.None)
    {
        var builder = Avaron.UI.Reactor.Factories.Column(name, accessor,
            editable: true, displayName: displayName, format: format, width: width, pin: pin);
        var fieldType = ((FieldDescriptor)builder).FieldType;
        var editor = fieldType == typeof(DateTimeOffset) ? Editors.DateOffset()
            : fieldType == typeof(DateOnly) ? Editors.DateOnly() : Editors.Date();
        return builder.WithEditor(editor).CellRenderer(CellRenderers.Date(format));
    }

    public static ColumnBuilder<T> TimeColumn<T>(
        string name, Func<T, object?> accessor,
        string format = "t", string? displayName = null,
        double? width = null, PinPosition pin = PinPosition.None)
    {
        var builder = Avaron.UI.Reactor.Factories.Column(name, accessor,
            editable: true, displayName: displayName, format: format, width: width, pin: pin);
        var fieldType = ((FieldDescriptor)builder).FieldType;
        var editor = fieldType == typeof(TimeOnly) ? Editors.TimeOnlyEditor() : Editors.TimeSpanEditor();
        return builder.WithEditor(editor).CellRenderer(CellRenderers.Time(format));
    }

    public static ColumnBuilder<T> ComboBoxColumn<T, TValue>(
        string name, Func<T, object?> accessor, IReadOnlyList<TValue> choices,
        string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Avaron.UI.Reactor.Factories.Column(name, accessor,
                editable: true, displayName: displayName, width: width, pin: pin)
            .WithEditor(Editors.Combo(choices)).CellRenderer(CellRenderers.Enum());

    public static ColumnBuilder<T> HyperlinkColumn<T>(
        string name, Func<T, object?> accessor,
        string? displayTextFormat = null, string? displayName = null,
        double? width = null, PinPosition pin = PinPosition.None)
    {
        var builder = Avaron.UI.Reactor.Factories.Column(name, accessor,
            editable: true, displayName: displayName, width: width, pin: pin);
        var editor = ((FieldDescriptor)builder).FieldType == typeof(Uri)
            ? Editors.Uri() : Editors.Text(placeholderText: "https://...");
        return builder.WithEditor(editor).CellRenderer(CellRenderers.Hyperlink(displayTextFormat));
    }

    public static ColumnBuilder<T> ColorColumn<T>(
        string name, Func<T, object?> accessor,
        string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Avaron.UI.Reactor.Factories.Column(name, accessor,
                editable: true, displayName: displayName, width: width, pin: pin)
            .WithEditor(Editors.ColorCompact()).CellRenderer(CellRenderers.ColorSwatch());
}
