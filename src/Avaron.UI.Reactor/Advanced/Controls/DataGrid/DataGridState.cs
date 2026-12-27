using Avaron.UI.Reactor.Data;

namespace Avaron.UI.Reactor.Controls;

/// <summary>Headless state model used by the DataGrid renderer.</summary>
public sealed class DataGridState<T>
{
    public static int MaxClientFallbackPageSize { get; set; } = 100_000;
    private readonly IDataSource<T> _source;
    private readonly List<FieldDescriptor> _allColumns;
    private readonly List<FieldDescriptor> _columns;
    private readonly List<T> _items = [];
    private readonly HashSet<RowKey> _selected = [];
    private readonly HashSet<RowKey> _expanded = [];
    private readonly HashSet<string> _hidden = new(StringComparer.Ordinal);
    private readonly List<SortDescriptor> _sorts = [];
    private readonly List<FilterDescriptor> _filters = [];
    private readonly Dictionary<string, double> _widths = new(StringComparer.Ordinal);
    private readonly Dictionary<RowKey, string> _commitErrors = [];
    private readonly HashSet<RowKey> _committing = [];
    private readonly InfiniteResource<T> _resource;
    private SelectionMode _selectionMode;
    private string _searchQuery = string.Empty;
    private RowKey? _anchor, _focused, _editingKey;
    private string? _editingColumn;
    private object? _editingValue;
    private Dictionary<string, object?>? _rowValues;
    private bool _rowEditing;
    private int _focusedRow = -1, _focusedCol = -1, _editingVersion, _selectionVersion;
    private ValidationContext? _editValidation;
    private CancellationTokenSource? _loadCts;

    public DataGridState(IDataSource<T> source, IReadOnlyList<FieldDescriptor> columns, SelectionMode selectionMode, int blockSize = 0)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _allColumns = columns?.ToList() ?? throw new ArgumentNullException(nameof(columns));
        _columns = [.. _allColumns]; _selectionMode = selectionMode;
        BlockSize = blockSize > 0 ? blockSize : 50;
        _resource = new InfiniteResource<T>(new InfiniteResourceOptions(BlockSize));
    }
    internal int BlockSize { get; }
    public IDataSource<T> Source => _source;
    public IReadOnlyList<FieldDescriptor> AllColumns => _allColumns;
    public IReadOnlyList<FieldDescriptor> Columns => _columns.Where(c => !_hidden.Contains(c.Name)).ToArray();
    public IReadOnlyList<SortDescriptor> Sorts => _sorts;
    public IReadOnlyList<FilterDescriptor> Filters => _filters;
    public IReadOnlyList<T> LoadedItems => _items;
    public IReadOnlySet<RowKey> SelectedKeys => _selected;
    public IReadOnlySet<RowKey> ExpandedRows => _expanded;
    public IReadOnlySet<string> HiddenColumns => _hidden;
    public InfiniteResource<T> RowsResource => _resource;
    public RowKey? AnchorKey => _anchor;
    public RowKey? FocusedKey => _focused;
    public RowKey? EditingRowKey => _editingKey;
    public string? EditingColumnName => _editingColumn;
    public object? EditingValue => _editingValue;
    public SelectionMode SelectionMode => _selectionMode;
    public ValidationContext? EditValidation => _editValidation;
    public bool IsEditing => _editingKey is not null;
    public bool IsRowEditing => _rowEditing;
    public bool IsLoading => _resource.LoadState is LoadState.Loading;
    public bool HasValidationErrors => _editValidation?.GetAllMessages().Any(m => m.Severity == Severity.Error) == true;
    public bool HasPendingCommits => _committing.Count > 0;
    public int EditingVersion => _editingVersion;
    public int FocusedRowIndex => _focusedRow;
    public int FocusedColIndex => _focusedCol;
    public int SelectionVersion => _selectionVersion;
    public int ItemCount => _resource.TotalCount ?? _items.Count;
    public int? TotalCount => _resource.TotalCount;
    public string SearchQuery => _searchQuery;
    public Action<RowKey, T, T>? CommitDispatcher { get; set; }
    public event Action? StateChanged;
    private void Changed() => StateChanged?.Invoke();

    public void SetSelectionMode(SelectionMode mode) { _selectionMode = mode; Changed(); }
    public bool IsSelected(RowKey key) => _selected.Contains(key);
    public bool IsExpanded(RowKey key) => _expanded.Contains(key);
    public bool IsCommitting(RowKey key) => _committing.Contains(key);
    public bool IsColumnVisible(string name) => !_hidden.Contains(name);
    public bool IsItemLoaded(int index) => index >= 0 && index < _items.Count;
    public T GetItemAt(int index) => IsItemLoaded(index) ? _items[index] : default!;
    public string? GetRowKeyAt(int index) => IsItemLoaded(index) ? _source.GetRowKey(_items[index]).Value : null;
    public int GetRowIndex(RowKey key) => _items.FindIndex(x => _source.GetRowKey(x).Equals(key));
    public IReadOnlyList<ValidationMessage> GetValidationMessages(string fieldName) => _editValidation?.GetMessages(fieldName) ?? [];
    public IReadOnlyList<ValidationMessage> GetAllValidationMessages() => _editValidation?.GetAllMessages() ?? [];
    public string? GetCommitError(RowKey key) => _commitErrors.TryGetValue(key, out var e) ? e : null;
    public SortDirection? GetSortDirection(string field) => _sorts.FirstOrDefault(s => s.Field == field)?.Direction;
    public FilterDescriptor? GetFilter(string field) => _filters.FirstOrDefault(f => f.Field == field);
    public double GetColumnWidth(string name) => _widths.TryGetValue(name, out var w) ? w : _allColumns.FirstOrDefault(c => c.Name == name)?.Width ?? double.NaN;

    public void ToggleSort(string field, bool additive = false) { var old = _sorts.FirstOrDefault(s => s.Field == field); if (!additive) _sorts.Clear(); _sorts.RemoveAll(s => s.Field == field); if (old is null || old.Direction == SortDirection.Descending) _sorts.Insert(0, new(field)); else if (additive) _sorts.Insert(0, new(field, SortDirection.Descending)); Changed(); _ = LoadDataAsync(); }
    public void SetFilter(FilterDescriptor filter) { _filters.RemoveAll(f => f.Field == filter.Field); _filters.Add(filter); Changed(); _ = LoadDataAsync(); }
    public void ClearFilter(string field) { _filters.RemoveAll(f => f.Field == field); Changed(); _ = LoadDataAsync(); }
    public void ClearAllFilters() { _filters.Clear(); Changed(); _ = LoadDataAsync(); }
    public void SetSearchQuery(string query) { _searchQuery = query ?? string.Empty; Changed(); _ = LoadDataAsync(); }

    public void ClearSelection() { if (_selected.Count == 0) return; _selected.Clear(); _selectionVersion++; Changed(); }
    public void SelectAll(IReadOnlyList<RowKey> keys) { if (_selectionMode == SelectionMode.None) return; _selected.Clear(); foreach (var key in keys) _selected.Add(key); _selectionVersion++; Changed(); }
    public void SelectRange(RowKey from, RowKey to, IReadOnlyList<RowKey> order) { var list = order.ToList(); var a = list.IndexOf(from); var b = list.IndexOf(to); if (a < 0 || b < 0) return; if (a > b) (a, b) = (b, a); _selected.Clear(); for (; a <= b; a++) _selected.Add(list[a]); _selectionVersion++; Changed(); }
    public void HandleRowClick(RowKey key, bool ctrlKey = false, bool shiftKey = false, IReadOnlyList<RowKey>? visibleOrder = null) { if (_selectionMode == SelectionMode.None) return; if (shiftKey && _anchor is { } a && visibleOrder is not null) SelectRange(a, key, visibleOrder); else { if (_selectionMode == SelectionMode.Single || !ctrlKey) _selected.Clear(); if (!_selected.Add(key) && ctrlKey) _selected.Remove(key); _anchor = key; _selectionVersion++; Changed(); } }
    public void ExpandRow(RowKey key) { _expanded.Add(key); Changed(); }
    public void CollapseRow(RowKey key) { _expanded.Remove(key); Changed(); }
    public void ToggleRowExpansion(RowKey key) { if (!_expanded.Add(key)) _expanded.Remove(key); Changed(); }
    public void CollapseAllRows() { _expanded.Clear(); Changed(); }

    public void HideColumn(string name) { _hidden.Add(name); Changed(); }
    public void ShowColumn(string name) { _hidden.Remove(name); Changed(); }
    public void ToggleColumnVisibility(string name) { if (!_hidden.Add(name)) _hidden.Remove(name); Changed(); }
    public void PinColumn(string name, PinPosition position) { var i = _allColumns.FindIndex(c => c.Name == name); if (i >= 0) _allColumns[i] = _allColumns[i] with { Pin = position }; Changed(); }
    public void ReorderColumn(int from, int to) { if ((uint)from >= (uint)_columns.Count || (uint)to >= (uint)_columns.Count) return; var c = _columns[from]; _columns.RemoveAt(from); _columns.Insert(to, c); Changed(); }
    public void ResizeColumn(string name, double width) { _widths[name] = Math.Max(0, width); Changed(); }
    public (IReadOnlyList<FieldDescriptor> Left, IReadOnlyList<FieldDescriptor> Center, IReadOnlyList<FieldDescriptor> Right) GetPinnedColumnGroups() => (Columns.Where(c => c.Pin == PinPosition.Left).ToArray(), Columns.Where(c => c.Pin == PinPosition.None).ToArray(), Columns.Where(c => c.Pin == PinPosition.Right).ToArray());

    public bool BeginEdit() => BeginEdit(Math.Max(0, _focusedRow), Math.Max(0, _focusedCol));
    public bool BeginEdit(int row, int col) { if (!IsItemLoaded(row) || (uint)col >= (uint)_columns.Count || _columns[col].IsReadOnly) return false; _editingKey = _source.GetRowKey(_items[row]); _editingColumn = _columns[col].Name; _editingValue = _columns[col].GetValue(_items[row]); _editingVersion++; _rowEditing = false; _editValidation = new(); Changed(); return true; }
    public bool BeginRowEdit(int row) { if (!IsItemLoaded(row)) return false; _editingKey = _source.GetRowKey(_items[row]); _rowEditing = true; _editingVersion++; _rowValues = _columns.ToDictionary(c => c.Name, c => c.GetValue(_items[row])); _editValidation = new(); Changed(); return true; }
    public void UpdateEditingValue(object? value) { _editingValue = value; _editingVersion++; Changed(); }
    public void UpdateRowEditValue(string column, object? value) { (_rowValues ??= [])[column] = value; _editingVersion++; Changed(); }
    public object? GetRowEditValue(string column) => _rowValues?.GetValueOrDefault(column);
    public bool IsColumnInRowEdit(RowKey key, string column) => _rowEditing && Equals(_editingKey, key) && _rowValues?.ContainsKey(column) == true;
    public (RowKey Key, T Item)? CommitEdit() { if (_editingKey is not { } key || _editingColumn is null) return null; var item = _items.FirstOrDefault(x => _source.GetRowKey(x).Equals(key)); var col = _columns.FirstOrDefault(c => c.Name == _editingColumn); if (item is null || col?.SetValue is null) return null; var updated = (T)col.SetValue(item!, _editingValue); EndEdit(); CommitDispatcher?.Invoke(key, item!, updated); return (key, updated); }
    public (RowKey Key, T Item)? CommitRowEdit() { if (_editingKey is not { } key || _rowValues is null) return null; var item = _items.FirstOrDefault(x => _source.GetRowKey(x).Equals(key)); if (item is null) return null; var updated = item; foreach (var c in _columns.Where(c => !c.IsReadOnly && c.SetValue is not null)) if (_rowValues.TryGetValue(c.Name, out var value)) updated = (T)c.SetValue!(updated!, value); EndEdit(); CommitDispatcher?.Invoke(key, item!, updated); return (key, updated); }
    private void EndEdit() { _editingKey = null; _editingColumn = null; _editingValue = null; _rowEditing = false; _rowValues = null; _editingVersion++; Changed(); }
    public (RowKey Key, T Item)? CommitAndMoveNext() => CommitEdit();
    public (RowKey Key, T Item)? CommitAndMovePrev() => CommitEdit();
    public void CancelEdit() { EndEdit(); }
    public void CancelRowEdit() => EndEdit();
    public void BeginAsyncCommit(RowKey key, T originalItem) { _committing.Add(key); Changed(); }
    public void CompleteAsyncCommit(RowKey key) { _committing.Remove(key); _commitErrors.Remove(key); Changed(); }
    public void FailAsyncCommit(RowKey key, string message) { _committing.Remove(key); _commitErrors[key] = message; Changed(); }
    public void DismissCommitError(RowKey key) { _commitErrors.Remove(key); Changed(); }
    public async Task ValidateFieldAsync(string fieldName, object? value, CancellationToken cancellationToken = default)
    {
        var column = _allColumns.FirstOrDefault(c => c.Name == fieldName);
        if (column is null) return;
        _editValidation ??= new ValidationContext();
        _editValidation.Clear(fieldName);
        foreach (var validator in column.Validators ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (validator.Validate(value, fieldName) is { } message) _editValidation.Add(message);
        }
        foreach (var validator in column.AsyncValidators ?? [])
            if (await validator.ValidateAsync(value, fieldName, cancellationToken).ConfigureAwait(false) is { } message)
                _editValidation.Add(message);
        Changed();
    }

    public void SetFocus(int row, int col) { _focusedRow = row; _focusedCol = col; _focused = IsItemLoaded(row) ? _source.GetRowKey(_items[row]) : null; Changed(); }
    public void MoveFocus(int dr, int dc) => SetFocus(Math.Clamp(_focusedRow + dr, 0, Math.Max(0, _items.Count - 1)), Math.Clamp(_focusedCol + dc, 0, Math.Max(0, _columns.Count - 1)));
    public void FocusHome() => SetFocus(0, 0);
    public void FocusEnd() => SetFocus(Math.Max(0, _items.Count - 1), Math.Max(0, _columns.Count - 1));
    public bool FocusNextCell() { if (_focusedCol + 1 >= _columns.Count) return false; SetFocus(_focusedRow, _focusedCol + 1); return true; }
    public bool FocusPrevCell() { if (_focusedCol <= 0) return false; SetFocus(_focusedRow, _focusedCol - 1); return true; }
    public bool FocusNextRowEditColumn() => FocusNextCell();
    public bool FocusPrevRowEditColumn() => FocusPrevCell();
    public void EnsureRangeLoaded(int first, int last) => _resource.EnsureRange(first, last);
    public Task LoadDataAsync(CancellationToken cancellationToken = default) { _loadCts?.Cancel(); _loadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); return LoadCore(_loadCts.Token); }
    private async Task LoadCore(CancellationToken token) { var page = await _source.GetPageAsync(new DataRequest { PageSize = MaxClientFallbackPageSize, Sort = _sorts.ToArray(), Filters = _filters.ToArray(), SearchQuery = _searchQuery }, token).ConfigureAwait(false); _items.Clear(); _items.AddRange(page.Items); _resource.ApplyPageResult(0, new Page<T, string>(page.Items, page.ContinuationToken, page.TotalCount)); Changed(); }
}
