using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Data;

namespace Avaron.UI.Reactor.Controls;

public enum SelectionMode
{
    None,
    Single,
    Multiple,
}

public enum EditMode
{
    Cell,
    Row,
}

public record CellContext<T>(T Row, RowKey Key, FieldDescriptor Column, object? Value,
    bool IsEditing, Action<object?> SetValue);

public record RowContext<T>(T Row, RowKey Key, int RowIndex, bool IsSelected,
    bool IsEditing, IReadOnlyList<Element> Cells);

public record HeaderContext(FieldDescriptor Column, SortDirection? CurrentSort,
    Action ToggleSort, Action<double> Resize);

public record DataGridElement<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
        DynamicallyAccessedMemberTypes.PublicConstructors)] T> : Element
{
    public new required IDataSource<T> Source { get; init; }
    public IReadOnlyList<FieldDescriptor>? Columns { get; init; }
    public TypeRegistry? Registry { get; init; }
    public Func<FieldDescriptor, FieldDescriptor>? ColumnOverrides { get; init; }
    public SelectionMode SelectionMode { get; init; } = SelectionMode.None;
    public Action<IReadOnlySet<RowKey>>? OnSelectionChanged { get; init; }
    public Func<RowKey, T, Task>? OnRowChanged { get; init; }
    public double? RowHeight { get; init; } = 40;
    public double EstimatedRowHeight { get; init; } = 40;
    public EditMode EditMode { get; init; } = EditMode.Cell;
    public bool ShowHeaders { get; init; } = true;
    public bool Editable { get; init; }
    public bool AllowColumnReorder { get; init; } = true;
    public bool AllowColumnResize { get; init; } = true;
    public bool ShowSearch { get; init; }
    public Func<T, RowKey, Element>? RowDetailTemplate { get; init; }
    public Func<CellContext<T>, Element>? CellTemplate { get; init; }
    public Func<RowContext<T>, Element>? RowTemplate { get; init; }
    public Func<HeaderContext, Element>? HeaderTemplate { get; init; }
    public Element? LoadingTemplate { get; init; }
    public Element? EmptyTemplate { get; init; }
    public Func<FieldDescriptor, double, Element>? PlaceholderCellTemplate { get; init; }
}

public sealed class DataGridComponent<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
        DynamicallyAccessedMemberTypes.PublicConstructors)] T> : Component<DataGridElement<T>>
{
    public override Element Render() => new WpfDataGridElement<T>(Props);
}

internal sealed record WpfDataGridElement<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
        DynamicallyAccessedMemberTypes.PublicConstructors)] T>(DataGridElement<T> Props) : WpfElement
{
    private sealed class Runtime
    {
        internal readonly ObservableCollection<T> Rows = [];
        internal readonly List<SortDescriptor> Sorts = [];
        internal readonly Dictionary<RowKey, EditSnapshot> Edits = [];
        internal IReadOnlyList<FieldDescriptor> Columns = [];
        internal IDataSource<T>? Source;
        internal long Generation;
        internal bool Applying;
        internal bool Loaded;
        internal SelectionMode SelectionMode;
        internal Action<IReadOnlySet<RowKey>>? SelectionChanged;
        internal SelectionChangedEventHandler? Selection;
        internal DataGridSortingEventHandler? Sorting;
        internal EventHandler<DataGridBeginningEditEventArgs>? BeginningEdit;
        internal EventHandler<DataGridCellEditEndingEventArgs>? CellEditEnding;
        internal Func<RowKey, T, Task>? RowChanged;
    }

    private sealed class EditSnapshot(IReadOnlyDictionary<FieldDescriptor, object?> values)
    {
        internal IReadOnlyDictionary<FieldDescriptor, object?> OriginalValues { get; } = values;
        internal Dictionary<FieldDescriptor, object?> Values { get; } = new(values);
    }

    private static readonly ConditionalWeakTable<DataGrid, Runtime> Runtimes = new();

    internal override FrameworkElement Create()
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            CanUserReorderColumns = Props.AllowColumnReorder,
            CanUserResizeColumns = Props.AllowColumnResize,
            HeadersVisibility = Props.ShowHeaders ? DataGridHeadersVisibility.Column : DataGridHeadersVisibility.None,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            IsReadOnly = !Props.Editable,
        };
        var runtime = Runtimes.GetValue(grid, static _ => new Runtime());
        runtime.SelectionMode = Props.SelectionMode;
        runtime.SelectionChanged = Props.OnSelectionChanged;
        runtime.RowChanged = Props.OnRowChanged;
        runtime.Selection = (_, _) => RaiseSelection(grid);
        runtime.Sorting = (_, e) => Sort(grid, e);
        runtime.BeginningEdit = (_, e) => BeginEdit(runtime, e.Row.Item);
        runtime.CellEditEnding = (_, e) => EndEdit(grid, runtime, e);
        grid.SelectionChanged += runtime.Selection;
        grid.Sorting += runtime.Sorting;
        grid.BeginningEdit += runtime.BeginningEdit;
        grid.CellEditEnding += runtime.CellEditEnding;
        return grid;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var grid = (DataGrid)control;
        var runtime = Runtimes.GetValue(grid, static _ => new Runtime());
        runtime.SelectionMode = Props.SelectionMode;
        runtime.SelectionChanged = Props.OnSelectionChanged;
        runtime.RowChanged = Props.OnRowChanged;
        grid.CanUserReorderColumns = Props.AllowColumnReorder;
        grid.CanUserResizeColumns = Props.AllowColumnResize;
        grid.HeadersVisibility = Props.ShowHeaders ? DataGridHeadersVisibility.Column : DataGridHeadersVisibility.None;
        grid.IsReadOnly = !Props.Editable;
        if (Props.RowHeight is > 0 and var height)
            grid.RowHeight = height;
        else
            grid.ClearValue(DataGrid.RowHeightProperty);

        var columns = Props.Columns ?? DataGridColumns.AutoColumns<T>(Props.Registry, Props.ColumnOverrides);
        if (previous is null || !SameColumns(runtime.Columns, columns))
        {
            runtime.Columns = columns;
            BuildColumns(grid, columns, Props.Editable);
        }

        var sourceChanged = !ReferenceEquals(runtime.Source, Props.Source);
        runtime.Source = Props.Source;
        if (sourceChanged || !runtime.Loaded)
            Load(grid, runtime, Props.Source, runtime.Sorts.ToArray());

        grid.SelectionMode = Props.SelectionMode == SelectionMode.Multiple
            ? DataGridSelectionMode.Extended
            : DataGridSelectionMode.Single;
    }

    internal override void Release(FrameworkElement control)
    {
        var grid = (DataGrid)control;
        if (!Runtimes.TryGetValue(grid, out var runtime))
            return;
        if (runtime.Selection is not null) grid.SelectionChanged -= runtime.Selection;
        if (runtime.Sorting is not null) grid.Sorting -= runtime.Sorting;
        if (runtime.BeginningEdit is not null) grid.BeginningEdit -= runtime.BeginningEdit;
        if (runtime.CellEditEnding is not null) grid.CellEditEnding -= runtime.CellEditEnding;
        runtime.Generation++;
        runtime.Edits.Clear();
        grid.Columns.Clear();
        grid.ItemsSource = null;
        Runtimes.Remove(grid);
    }

    private static bool SameColumns(IReadOnlyList<FieldDescriptor> a, IReadOnlyList<FieldDescriptor> b)
    {
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (a[i].Name != b[i].Name || a[i].DisplayName != b[i].DisplayName ||
                a[i].Width != b[i].Width || a[i].IsReadOnly != b[i].IsReadOnly)
                return false;
        return true;
    }

    private static void BuildColumns(DataGrid grid, IReadOnlyList<FieldDescriptor> columns, bool editable)
    {
        grid.Columns.Clear();
        foreach (var descriptor in columns)
        {
            if (descriptor.CellRenderer is not null || descriptor.Editor is not null)
            {
                grid.Columns.Add(BuildElementColumn(grid, descriptor, editable));
                continue;
            }

            var binding = new Binding(descriptor.Name)
            {
                Mode = editable && !descriptor.IsReadOnly ? BindingMode.TwoWay : BindingMode.OneWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                ValidatesOnExceptions = true,
                ValidatesOnDataErrors = true,
            };
            if (descriptor.FormatValue is not null)
                binding.Converter = new FieldValueConverter(descriptor.FormatValue);
            var column = new DataGridTextColumn
            {
                Header = descriptor.DisplayName ?? descriptor.Name,
                SortMemberPath = descriptor.Name,
                Binding = binding,
                IsReadOnly = !editable || descriptor.IsReadOnly,
                CanUserSort = descriptor.Sortable,
            };
            if (descriptor.Width is > 0 and var width)
                column.Width = new DataGridLength(width, DataGridLengthUnitType.Pixel);
            if (descriptor.MinWidth is > 0 and var min) column.MinWidth = min;
            if (descriptor.MaxWidth is > 0 and var max) column.MaxWidth = max;
            grid.Columns.Add(column);
        }
    }

    private static DataGridColumn BuildElementColumn(
        DataGrid grid, FieldDescriptor descriptor, bool editable)
    {
        var column = new DataGridTemplateColumn
        {
            Header = descriptor.DisplayName ?? descriptor.Name,
            SortMemberPath = descriptor.Name,
            IsReadOnly = !editable || descriptor.IsReadOnly || descriptor.Editor is null,
            CanUserSort = descriptor.Sortable,
            CellTemplate = CreateCellTemplate(descriptor),
        };
        if (editable && !descriptor.IsReadOnly && descriptor.Editor is not null)
        {
            column.CellEditingTemplate = CreateEditingTemplate(grid, descriptor);
        }

        if (descriptor.Width is > 0 and var width)
            column.Width = new DataGridLength(width, DataGridLengthUnitType.Pixel);
        if (descriptor.MinWidth is > 0 and var min) column.MinWidth = min;
        if (descriptor.MaxWidth is > 0 and var max) column.MaxWidth = max;
        return column;
    }

    private static DataTemplate CreateCellTemplate(FieldDescriptor descriptor)
    {
        var factory = new FrameworkElementFactory(typeof(ReactorCellHost));
        var renderer = descriptor.CellRenderer ?? new Func<object, Element>(value =>
            Factories.TextBlock(descriptor.FormatValue?.Invoke(value) ?? value?.ToString() ?? string.Empty));
        factory.SetValue(ReactorCellHost.RendererProperty,
            new Func<object, Element>(row => row is T
                ? renderer(descriptor.GetValue(row)!)
                : Factories.Empty()));
        return new DataTemplate { VisualTree = factory };
    }

    private static DataTemplate CreateEditingTemplate(DataGrid grid, FieldDescriptor descriptor)
    {
        var factory = new FrameworkElementFactory(typeof(ReactorCellHost));
        factory.SetValue(ReactorCellHost.EditorProperty,
            new Func<object, Action<object>, Element>((row, changed) => row is T
                ? descriptor.Editor!(descriptor.GetValue(row)!, changed)
                : Factories.Empty()));
        factory.SetValue(ReactorCellHost.ApplyProperty,
            new Action<object, object?>((row, value) => ApplyEditorValue(grid, descriptor, row, value)));
        return new DataTemplate { VisualTree = factory };
    }

    private static void ApplyEditorValue(
        DataGrid grid, FieldDescriptor descriptor, object row, object? value)
    {
        if (!Runtimes.TryGetValue(grid, out var runtime) || runtime.Source is null ||
            descriptor.SetValue is null)
            return;

        if (row is not T typedRow) return;
        var key = runtime.Source.GetRowKey(typedRow);
        if (runtime.Edits.TryGetValue(key, out var snapshot))
        {
            snapshot.Values[descriptor] = value;
            return;
        }

        // If WPF did not raise BeginningEdit (for example when a template is
        // focused programmatically), keep the native binding useful by
        // applying the value immediately.
        var updated = descriptor.SetValue(typedRow!, value);
        if (updated is T replacement && !ReferenceEquals(replacement, typedRow))
        {
            var index = runtime.Rows.IndexOf(typedRow);
            if (index >= 0) runtime.Rows[index] = replacement;
        }
    }

    private static void BeginEdit(Runtime runtime, object? item)
    {
        if (item is not T row || runtime.Source is null) return;
        var key = runtime.Source.GetRowKey(row);
        if (runtime.Edits.ContainsKey(key)) return;
        var values = runtime.Columns.ToDictionary(
            static column => column,
            column => column.GetValue(row));
        runtime.Edits[key] = new EditSnapshot(values);
    }

    private static void EndEdit(
        DataGrid grid, Runtime runtime, DataGridCellEditEndingEventArgs args)
    {
        if (args.Row.Item is not T row || runtime.Source is null) return;
        var key = runtime.Source.GetRowKey(row);
        if (!runtime.Edits.Remove(key, out var snapshot)) return;
        if (args.EditAction == DataGridEditAction.Cancel)
        {
            var restoredRow = row;
            foreach (var column in runtime.Columns)
            {
                if (column.SetValue is not null && snapshot.OriginalValues.TryGetValue(column, out var value))
                {
                    var updated = column.SetValue(restoredRow!, value);
                    if (updated is T replacement) restoredRow = replacement;
                }
            }
            var restoreIndex = runtime.Rows.IndexOf(row);
            if (restoreIndex >= 0 && !ReferenceEquals(restoredRow, row))
                runtime.Rows[restoreIndex] = restoredRow;
            return;
        }

        var committedRow = row;
        foreach (var column in runtime.Columns)
        {
            if (column.SetValue is not null && snapshot.Values.TryGetValue(column, out var value))
            {
                var updated = column.SetValue(committedRow!, value);
                if (updated is T replacement) committedRow = replacement;
            }
        }

        var rowIndex = runtime.Rows.IndexOf(row);
        if (rowIndex >= 0 && !ReferenceEquals(committedRow, row)) runtime.Rows[rowIndex] = committedRow;
        if (runtime.RowChanged is { } changed)
        {
            var changedKey = runtime.Source.GetRowKey(committedRow);
            _ = changed(changedKey, committedRow);
        }
    }

    private static void Load(DataGrid grid, Runtime runtime, IDataSource<T> source,
        IReadOnlyList<SortDescriptor> sorts)
    {
        var generation = ++runtime.Generation;
        runtime.Loaded = false;
        DataPage<T>? page = null;
        try
        {
            var task = source.GetPageAsync(new DataRequest
            {
                // WPF materializes the page in one native ItemsControl. Keep
                // the client-side fallback bounded like the Advanced grid,
                // while still showing ordinary in-memory sources in full.
                PageSize = 100_000,
                Sort = sorts,
            });
            if (task.IsCompletedSuccessfully)
                page = task.Result;
            else
                _ = task.ContinueWith(t =>
                {
                    if (!t.IsCanceled && !t.IsFaulted)
                        grid.Dispatcher.BeginInvoke(() => ApplyPage(grid, runtime, generation, t.Result));
                }, TaskScheduler.Default);
        }
        catch
        {
            runtime.Loaded = true;
        }
        if (page is not null) ApplyPage(grid, runtime, generation, page);
    }

    private static void ApplyPage(DataGrid grid, Runtime runtime, long generation, DataPage<T> page)
    {
        if (generation != runtime.Generation) return;
        runtime.Applying = true;
        try
        {
            runtime.Rows.Clear();
            foreach (var item in page.Items) runtime.Rows.Add(item);
            grid.ItemsSource = runtime.Rows;
            runtime.Loaded = true;
        }
        finally
        {
            runtime.Applying = false;
        }
    }

    private static void RaiseSelection(DataGrid grid)
    {
        if (!Runtimes.TryGetValue(grid, out var runtime) || runtime.Applying ||
            runtime.SelectionMode == SelectionMode.None || runtime.SelectionChanged is null)
            return;
        var keys = new HashSet<RowKey>();
        foreach (var row in grid.SelectedItems.OfType<T>())
            if (runtime.Source is not null) keys.Add(runtime.Source.GetRowKey(row));
        runtime.SelectionChanged(keys);
    }

    private static void Sort(DataGrid grid, DataGridSortingEventArgs args)
    {
        if (!Runtimes.TryGetValue(grid, out var runtime) || runtime.Source is null ||
            !args.Column.CanUserSort)
            return;
        args.Handled = true;
        var field = args.Column.SortMemberPath;
        if (string.IsNullOrWhiteSpace(field)) return;
        var old = runtime.Sorts.FirstOrDefault(s => s.Field == field);
        var direction = old is null || old.Direction == SortDirection.Descending
            ? SortDirection.Ascending
            : SortDirection.Descending;
        runtime.Sorts.RemoveAll(s => s.Field == field);
        runtime.Sorts.Insert(0, new SortDescriptor(field, direction));
        foreach (var column in grid.Columns) column.SortDirection = null;
        args.Column.SortDirection = direction == SortDirection.Ascending
            ? ListSortDirection.Ascending : ListSortDirection.Descending;
        Load(grid, runtime, runtime.Source, runtime.Sorts.ToArray());
    }

    private sealed class FieldValueConverter(Func<object?, string> formatter) : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter,
            System.Globalization.CultureInfo culture) => formatter(value);

        public object ConvertBack(object value, Type targetType, object? parameter,
            System.Globalization.CultureInfo culture) => Binding.DoNothing;
    }
}

/// <summary>
/// Hosts a Reactor renderer/editor inside a native WPF DataGrid template. A
/// separate ReactorHost is created per realized cell and disposed when WPF
/// virtualizes the cell away, so event subscriptions do not survive recycling.
/// </summary>
internal sealed class ReactorCellHost : ContentControl
{
    internal static readonly DependencyProperty RendererProperty =
        DependencyProperty.Register(nameof(Renderer), typeof(object), typeof(ReactorCellHost),
            new FrameworkPropertyMetadata(null, OnTemplatePropertyChanged));

    internal static readonly DependencyProperty EditorProperty =
        DependencyProperty.Register(nameof(Editor), typeof(object), typeof(ReactorCellHost),
            new FrameworkPropertyMetadata(null, OnTemplatePropertyChanged));

    internal static readonly DependencyProperty ApplyProperty =
        DependencyProperty.Register(nameof(Apply), typeof(object), typeof(ReactorCellHost),
            new FrameworkPropertyMetadata(null, OnTemplatePropertyChanged));

    private ReactorHost? _host;
    private bool _loaded;
    private bool _rendering;
    private bool _hasEditorValue;
    private object? _editorValue;

    internal object? Renderer
    {
        get => GetValue(RendererProperty);
        set => SetValue(RendererProperty, value);
    }

    internal object? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    internal object? Apply
    {
        get => GetValue(ApplyProperty);
        set => SetValue(ApplyProperty, value);
    }

    public ReactorCellHost()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        DataContextChanged += (_, _) =>
        {
            _hasEditorValue = false;
            _editorValue = null;
            RenderCurrent();
        };
        Loaded += (_, _) =>
        {
            _loaded = true;
            RenderCurrent();
        };
        Unloaded += (_, _) =>
        {
            _loaded = false;
            DisposeHost();
        };
    }

    private static void OnTemplatePropertyChanged(DependencyObject sender,
        DependencyPropertyChangedEventArgs args)
    {
        if (sender is ReactorCellHost host && host._loaded)
            host.RenderCurrent();
    }

    private void RenderCurrent()
    {
        if (!_loaded || _rendering || DataContext is null) return;
        var renderer = Renderer as Func<object, Element>;
        var editor = Editor as Func<object, Action<object>, Element>;
        if (renderer is null && editor is null)
        {
            DisposeHost();
            Content = null;
            return;
        }

        _rendering = true;
        try
        {
            _host ??= new ReactorHost
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
            };
            if (!ReferenceEquals(Content, _host)) Content = _host;

            var row = DataContext;
            Element element;
            if (renderer is not null)
            {
                element = renderer(GetCellValue(row));
            }
            else
            {
                var apply = Apply as Action<object, object?>;
                var currentValue = _hasEditorValue ? _editorValue : GetCellValue(row);
                element = editor!(currentValue!, value =>
                {
                    _hasEditorValue = true;
                    _editorValue = value;
                    apply?.Invoke(row, value);
                    RenderCurrent();
                });
            }

            _host.Mount(_ => element);
        }
        finally
        {
            _rendering = false;
        }
    }

    private static object GetCellValue(object row) => row;

    private void DisposeHost()
    {
        if (_host is null) return;
        _host.Dispose();
        _host = null;
        Content = null;
    }
}

public static class DataGridColumns
{
    public static IReadOnlyList<FieldDescriptor> AutoColumns<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties |
            DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        TypeRegistry? registry = null,
        Func<FieldDescriptor, FieldDescriptor>? overrides = null)
    {
        return typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.GetIndexParameters().Length == 0 && p.CanRead)
            .Where(static p => p.GetCustomAttribute<PropertyHiddenAttribute>() is null)
            .Select((property, index) =>
            {
                var descriptor = ReflectionTypeMetadataProvider.CreateDescriptor(property, index);
                if (property.GetCustomAttribute<ColumnWidthAttribute>() is { } width)
                    descriptor = descriptor with
                    {
                        Width = width.Width,
                        MinWidth = width.MinWidth > 0 ? width.MinWidth : null,
                        MaxWidth = width.MaxWidth > 0 ? width.MaxWidth : null,
                    };
                if (property.GetCustomAttribute<ColumnPinAttribute>() is { } pin)
                    descriptor = descriptor with { Pin = pin.Position };
                if (property.GetCustomAttribute<NotSortableAttribute>() is not null)
                    descriptor = descriptor with { Sortable = false };
                if (property.GetCustomAttribute<NotFilterableAttribute>() is not null)
                    descriptor = descriptor with { Filterable = false };
                if (registry is not null)
                    descriptor = descriptor with
                    {
                        Editor = registry.ResolveEditor(property.PropertyType, EditorTier.Compact) ?? descriptor.Editor,
                        CellRenderer = registry.GetCellRenderer(property.PropertyType) ?? descriptor.CellRenderer,
                        FormatValue = registry.GetFormatter(property.PropertyType) ?? descriptor.FormatValue,
                    };
                return overrides?.Invoke(descriptor) ?? descriptor;
            })
            .Where(static descriptor => descriptor.Order != int.MaxValue)
            .OrderBy(static d => d.Order)
            .ThenBy(static d => d.Name, StringComparer.Ordinal)
            .ToArray();
    }
}

public sealed class ColumnBuilder<T>
{
    private FieldDescriptor _descriptor;

    internal ColumnBuilder(FieldDescriptor descriptor) => _descriptor = descriptor;

    public ColumnBuilder<T> Width(double? width = null, double? min = null, double? max = null,
        double? flex = null)
    {
        _descriptor = _descriptor with
        {
            Width = width ?? _descriptor.Width,
            MinWidth = min ?? _descriptor.MinWidth,
            MaxWidth = max ?? _descriptor.MaxWidth,
            Flex = flex ?? _descriptor.Flex,
        };
        return this;
    }

    public ColumnBuilder<T> NotSortable()
    {
        _descriptor = _descriptor with { Sortable = false };
        return this;
    }

    public ColumnBuilder<T> NotFilterable()
    {
        _descriptor = _descriptor with { Filterable = false };
        return this;
    }

    public ColumnBuilder<T> CellRenderer(Func<object, Element> renderer)
    {
        _descriptor = _descriptor with { CellRenderer = renderer };
        return this;
    }

    public ColumnBuilder<T> Validate(params IValidator[] validators)
    {
        _descriptor = _descriptor with
        {
            Validators = [.. (_descriptor.Validators ?? Array.Empty<IValidator>()), .. validators],
        };
        return this;
    }

    public ColumnBuilder<T> ValidateAsync(params IAsyncValidator[] validators)
    {
        _descriptor = _descriptor with
        {
            AsyncValidators = [.. (_descriptor.AsyncValidators ?? Array.Empty<IAsyncValidator>()), .. validators],
        };
        return this;
    }

    public ColumnBuilder<T> WithEditor(Func<object, Action<object>, Element> editor)
    {
        _descriptor = _descriptor with { Editor = editor };
        return this;
    }

    public FieldDescriptor Build() => _descriptor;

    public static implicit operator FieldDescriptor(ColumnBuilder<T> builder) => builder._descriptor;
}

public static class DataGridEventExtensions
{
    public static DataGridElement<T> SelectionChanged<T>(this DataGridElement<T> element,
        Action<IReadOnlySet<RowKey>>? handler) => element with { OnSelectionChanged = handler };
}
