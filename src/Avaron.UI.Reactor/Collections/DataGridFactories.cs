using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Avaron.UI.Reactor.Controls;
using Avaron.UI.Reactor.Data;

namespace Avaron.UI.Reactor;

public static partial class Factories
{
    public static ColumnBuilder<T> Column<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
            DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        string name,
        Func<T, object?> accessor,
        bool editable = false,
        string? displayName = null,
        string? format = null,
        double? width = null,
        PinPosition pin = PinPosition.None)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(accessor);
        var property = typeof(T).GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Func<object, object?, object>? setter = null;
        if (editable && property?.SetMethod is not null)
            setter = (owner, value) =>
            {
                property.SetValue(owner, value);
                return owner;
            };
        var descriptor = new FieldDescriptor
        {
            Name = name,
            DisplayName = displayName ?? name,
            FieldType = property?.PropertyType ?? typeof(object),
            GetValue = owner => accessor((T)owner),
            SetValue = setter,
            IsReadOnly = !editable || setter is null,
            Width = width,
            Pin = pin,
            FormatValue = format is null ? null : value => value is IFormattable formattable
                ? formattable.ToString(format, null) : value?.ToString() ?? string.Empty,
        };
        return new ColumnBuilder<T>(descriptor);
    }

    public static IReadOnlyList<FieldDescriptor> AutoColumns<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
            DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        TypeRegistry? registry = null,
        Func<FieldDescriptor, FieldDescriptor>? overrides = null) =>
        DataGridColumns.AutoColumns<T>(registry, overrides);

    public static ComponentElement<DataGridElement<T>> DataGrid<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
            DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        IDataSource<T> source,
        IReadOnlyList<FieldDescriptor> columns,
        TypeRegistry? registry = null,
        Controls.SelectionMode selectionMode = Controls.SelectionMode.None,
        Action<IReadOnlySet<RowKey>>? onSelectionChanged = null,
        Func<RowKey, T, Task>? onRowChanged = null,
        double? rowHeight = 40,
        bool editable = false,
        Controls.EditMode editMode = Controls.EditMode.Cell,
        Func<CellContext<T>, Element>? cellTemplate = null,
        Func<RowContext<T>, Element>? rowTemplate = null,
        Func<HeaderContext, Element>? headerTemplate = null,
        Element? loadingTemplate = null,
        Element? emptyTemplate = null,
        bool showSearch = false,
        Func<T, RowKey, Element>? rowDetailTemplate = null,
        Func<FieldDescriptor, double, Element>? placeholderCellTemplate = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(columns);
        var props = new DataGridElement<T>
        {
            Source = source,
            Columns = columns,
            Registry = registry,
            SelectionMode = selectionMode,
            OnSelectionChanged = onSelectionChanged,
            OnRowChanged = onRowChanged,
            RowHeight = rowHeight,
            Editable = editable,
            EditMode = editMode,
            CellTemplate = cellTemplate,
            RowTemplate = rowTemplate,
            HeaderTemplate = headerTemplate,
            LoadingTemplate = loadingTemplate,
            EmptyTemplate = emptyTemplate,
            ShowSearch = showSearch,
            RowDetailTemplate = rowDetailTemplate,
            PlaceholderCellTemplate = placeholderCellTemplate,
        };
        return Component<Controls.DataGridComponent<T>, DataGridElement<T>>(props)
            .WithKey($"dg-{typeof(T).Name}-{source.GetHashCode()}");
    }

    public static ComponentElement<DataGridElement<T>> DataGrid<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
            DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        IDataSource<T> source,
        TypeRegistry registry,
        Func<FieldDescriptor, FieldDescriptor>? columnOverrides = null,
        Controls.SelectionMode selectionMode = Controls.SelectionMode.None,
        Action<IReadOnlySet<RowKey>>? onSelectionChanged = null,
        Func<RowKey, T, Task>? onRowChanged = null,
        double? rowHeight = 40,
        bool editable = false,
        Controls.EditMode editMode = Controls.EditMode.Cell,
        Element? loadingTemplate = null,
        Element? emptyTemplate = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(registry);
        var props = new DataGridElement<T>
        {
            Source = source,
            Registry = registry,
            ColumnOverrides = columnOverrides,
            SelectionMode = selectionMode,
            OnSelectionChanged = onSelectionChanged,
            OnRowChanged = onRowChanged,
            RowHeight = rowHeight,
            Editable = editable,
            EditMode = editMode,
            LoadingTemplate = loadingTemplate,
            EmptyTemplate = emptyTemplate,
        };
        return Component<Controls.DataGridComponent<T>, DataGridElement<T>>(props)
            .WithKey($"dg-{typeof(T).Name}-{source.GetHashCode()}");
    }
}
