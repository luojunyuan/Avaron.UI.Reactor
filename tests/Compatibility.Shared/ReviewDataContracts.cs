using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;

namespace Compatibility;

internal static class ReviewDataContracts
{
    private sealed class Item(int id, string name) : INotifyPropertyChanged
    {
        public int Id { get; } = id;
        private string _name = name;
        public string Name
        {
            get => _name;
            set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static string EnumValues<T>() where T : struct, Enum =>
        string.Join(",", Enum.GetValues<T>().Select(v => v + "=" + Convert.ToInt64(v, CultureInfo.InvariantCulture)));

    // Diagnostic only. These cases expose culture-sensitive differences for
    // the implementation owner without changing the regression oracle.
    internal static string[] CultureDifferences()
    {
        var rows = new[] { new Item(1, "I"), new Item(2, "ı"), new Item(3, "İ"),
            new Item(4, "i"), new Item(5, "café"), new Item(6, "cafe\u0301") };
        var source = new ListDataSource<Item>(rows, item => item.Id);
        string Read(DataRequest request) => string.Join(",", source.GetPageAsync(request).GetAwaiter().GetResult().Items.Select(i => i.Id));
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        return
        [
            "tr-search:" + Read(new DataRequest { Culture = tr, SearchQuery = "ı" }),
            "tr-start:" + Read(new DataRequest { Culture = tr, Filters = new[] { new FilterDescriptor("Name", FilterOperator.StartsWith, "ı") } }),
            "fr-contains:" + Read(new DataRequest { Culture = fr, Filters = new[] { new FilterDescriptor("Name", FilterOperator.Contains, "café") } }),
            "fr-end:" + Read(new DataRequest { Culture = fr, Filters = new[] { new FilterDescriptor("Name", FilterOperator.EndsWith, "é") } }),
            "tr-sort:" + Read(new DataRequest { Culture = tr, Sort = new[] { new SortDescriptor("Name") } }),
            "exact:" + Read(new DataRequest { Culture = fr, Filters = new[] { new FilterDescriptor("Name", FilterOperator.Equals, "café") } })
        ];
    }

    internal static async Task<string[]> ObserveAsync()
    {
        var values = new List<string>();
        int[] items = [1, 2];
        var page = new DataPage<int>(items, "next", 4);
        var (rows, token, total) = page;
        var pageCopy = page with { ContinuationToken = null };
        values.Add("page:" + string.Join(",", rows) + "/" + token + "/" + total + "/" +
            page.Equals(new DataPage<int>(items, "next", 4)) + "/" + page.Equals((object)pageCopy) + "/" +
            (page.GetHashCode() == new DataPage<int>(items, "next", 4).GetHashCode()) + "/" + page.ToString());

        var filter = new FilterDescriptor(Field: "Name", Operator: FilterOperator.Between, Value: "A", ValueTo: "Z");
        var (field, op, from, to) = filter;
        var filterCopy = filter with { Value = "B" };
        values.Add("filter:" + field + "/" + op + "/" + from + "/" + to + "/" +
            filter.Equals(new FilterDescriptor("Name", FilterOperator.Between, "A", "Z")) + "/" +
            filter.Equals((object)filterCopy) + "/" +
            (filter.GetHashCode() == new FilterDescriptor("Name", FilterOperator.Between, "A", "Z").GetHashCode()) + "/" + filter.ToString());
        var sort = new SortDescriptor("Name", SortDirection.Descending);
        var (sortField, direction) = sort;
        var sortCopy = sort with { Direction = SortDirection.Ascending };
        values.Add("sort:" + sortField + "/" + direction + "/" + sort.Equals(new SortDescriptor("Name", SortDirection.Descending)) +
            "/" + sort.Equals((object)sortCopy) + "/" + (sort.GetHashCode() == new SortDescriptor("Name", SortDirection.Descending).GetHashCode()) +
            "/" + sort.ToString());

        RowKey textKey = "abc";
        RowKey numberKey = 42;
        RowKey guidKey = Guid.Parse("00000000-0000-0000-0000-000000000001");
        textKey.Deconstruct(out var keyValue);
        var keyCopy = textKey with { Value = "xyz" };
        values.Add("keys:" + keyValue + "/" + numberKey + "/" + guidKey + "/" + textKey.Equals(new RowKey("abc")) +
            "/" + textKey.Equals((object)keyCopy) + "/" + (textKey.GetHashCode() == new RowKey("abc").GetHashCode()));
        values.Add("operators:" + EnumValues<FilterOperator>() + "/" + EnumValues<SortDirection>() + "/" + EnumValues<DataSourceCapabilities>());

        var first = new Item(1, "Ada");
        var second = new Item(2, "Grace");
        var collection = new ObservableCollection<Item> { first, second };
        var source = new ObservableListDataSource<Item>(collection, item => item.Id);
        IDataSource<Item> read = source;
        IObservableDataSource<Item> observable = source;
        int changes = 0;
        observable.DataChanged += (_, _) => changes++;
        var initial = await read.GetPageAsync(new DataRequest { PageSize = 1 });
        var next = await read.GetPageAsync(new DataRequest { PageSize = 1, ContinuationToken = initial.ContinuationToken });
        values.Add("pages:" + initial.Items[0].Name + "/" + initial.ContinuationToken + "/" + initial.TotalCount +
            "/" + next.Items[0].Name + "/" + (next.ContinuationToken ?? "end") + "/" + read.GetRowKey(first) +
            "/" + (int)read.Capabilities);
        first.Name = "Ada2";
        collection.Add(new Item(3, "Linus"));
        collection.Remove(second);
        second.Name = "removed";
        var filtered = await read.GetPageAsync(new DataRequest
        {
            Filters = new[] { new FilterDescriptor("Name", FilterOperator.StartsWith, "A") },
            Sort = new[] { new SortDescriptor("Name", SortDirection.Descending) }
        });
        values.Add("changes:" + changes + "/" + string.Join(",", filtered.Items.Select(i => i.Name)) + "/" + filtered.TotalCount);
        source.Dispose();
        source.Dispose();
        first.Name = "disposed";
        collection.Add(new Item(4, "after"));
        values.Add("disposed:" + changes);

        IMutableDataSource<Item> mutable = new ListDataSource<Item>(new[] { new Item(7, "old") }, item => item.Id);
        var created = await mutable.CreateAsync(new Item(8, "new"));
        var updated = await mutable.UpdateAsync(7, new Item(7, "updated"));
        await mutable.DeleteAsync(8);
        var remaining = await mutable.GetPageAsync(new DataRequest());
        string cancellation;
        try { await mutable.GetPageAsync(new DataRequest(), new CancellationToken(true)); cancellation = "none"; }
        catch (OperationCanceledException ex) { cancellation = ex.GetType().Name; }
        values.Add("mutation:" + created.Name + "/" + updated.Name + "/" + remaining.Items[0].Name + "/" +
            remaining.TotalCount + "/" + cancellation);
        return values.ToArray();
    }
}
