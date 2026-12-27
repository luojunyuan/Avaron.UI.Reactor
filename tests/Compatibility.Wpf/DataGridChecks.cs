using System.Windows.Threading;
using Avaron.UI.Reactor.Controls;
using Avaron.UI.Reactor.Data;

namespace Compatibility;

internal static class DataGridChecks
{
    private sealed record Row(int Id, string Name);

    private sealed class TrackingSource(IDataSource<Row> inner) : IDataSource<Row>
    {
        public List<DataRequest> Requests { get; } = [];
        public DataSourceCapabilities Capabilities => inner.Capabilities;
        public RowKey GetRowKey(Row item) => inner.GetRowKey(item);

        public async Task<DataPage<Row>> GetPageAsync(
            DataRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return await inner.GetPageAsync(request, cancellationToken);
        }
    }

    public static async Task RunAsync(ReactorHost host)
    {
        var inner = new Avaron.UI.Reactor.Data.Providers.ListDataSource<Row>(
            Enumerable.Range(0, 120).Select(i => new Row(i, $"Row {i:000}")),
            row => row.Id);
        var source = new TrackingSource(inner);
        var columns = new FieldDescriptor[]
        {
            new()
            {
                Name = "Id", FieldType = typeof(int), IsReadOnly = true,
                GetValue = value => ((Row)value).Id,
            },
            new()
            {
                Name = "Name", FieldType = typeof(string),
                GetValue = value => ((Row)value).Name,
                SetValue = (owner, value) => ((Row)owner) with { Name = (string)(value ?? string.Empty) },
            },
        };

        var state = new DataGridState<Row>(source, columns,
            Avaron.UI.Reactor.Controls.SelectionMode.Multiple, blockSize: 20);
        await state.LoadDataAsync();
        if (state.ItemCount != 120 || state.TotalCount != 120 || state.LoadedItems.Count != 20)
            throw new Exception("DataGrid did not load its first page with the configured block size.");
        if (source.Requests.Count != 1 || source.Requests[0].PageSize != 20)
            throw new Exception("DataGrid changed the source page size or fetched more than one initial page.");

        state.EnsureRangeLoaded(100, 110);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (!state.IsItemLoaded(80) || !state.IsItemLoaded(119) || state.IsItemLoaded(140))
            throw new Exception("DataGrid range prefetch did not load the expected pages.");

        state.HandleRowClick((RowKey)3);
        state.HandleRowClick((RowKey)7, shiftKey: true,
            visibleOrder: Enumerable.Range(0, 20).Select(i => (RowKey)i).ToArray());
        if (state.SelectedKeys.Count != 5 || !state.IsSelected((RowKey)5))
            throw new Exception("DataGrid range selection did not preserve visible row order.");

        state.SetFocus(0, 1);
        if (!state.BeginEdit()) throw new Exception("DataGrid refused an editable cell.");
        state.UpdateEditingValue("Edited");
        var committed = state.CommitEdit();
        if (committed is null || state.GetItemAt(0)?.Name != "Edited")
            throw new Exception("DataGrid edit commit did not update the optimistic row.");

        state.BeginAsyncCommit(committed.Value.Key, new Row(0, "Row 000"));
        state.FailAsyncCommit(committed.Value.Key, "rejected");
        if (state.GetItemAt(0)?.Name != "Row 000" || state.GetCommitError(committed.Value.Key) != "rejected")
            throw new Exception("DataGrid failed commit did not revert the row and retain its error.");

    }
}
