namespace Compatibility;

internal static class SharedServices
{
    public static string[] Persistence()
    {
        using var defaults = new WindowPersistedScope();
        using var window = new WindowPersistedScope(capacity: 2);
        using var application = new ApplicationPersistedScope(capacity: 8);
        window.Set("first", 1);
        window.Set("second", 2);
        var hit = window.TryGet<int>("first", out var first);
        window.Set("third", 3);
        var second = window.TryGet<int>("second", out _);
        var retained = window.TryGet<int>("first", out _);
        var result = new List<string> { $"{defaults.Capacity}/{window.Capacity}/{application.Capacity}",
            $"{hit}:{first}:{second}:{retained}:{window.Count}" };
        window.Remove("first");
        result.Add($"removed:{window.Count}:{window.TryGet<int>("first", out _)}");
        foreach (string key in new[] { " ", new string('x', 256), new string('x', 257) })
        {
            try { window.Set(key, 42); result.Add("set"); }
            catch (ArgumentException ex) { result.Add(ex.GetType().Name); }
        }
        for (int i = 0; i < 8; i++) application.Set($"k{i}", i);
        application.TryGet<int>("k0", out _);
        result.Add($"trim:{application.Trim(6)}:{application.Count}");
        result.Add($"pressure:{application.ApplyMemoryPressureTrim()}:{application.Count}");
        result.Add($"recent:{application.TryGet<int>("k0", out _)}:{application.TryGet<int>("k1", out _)}");
        window.Dispose();
        window.Set("disposed", 42);
        result.Add($"disposed:{window.Count}:{window.TryGet<int>("disposed", out _)}");
        return result.ToArray();
    }

    public static string[] Descriptors()
    {
        var value = new Ref<int>(initial: 4);
        var button = new ButtonElement(Label: "next", OnClick: () => value.Current++);
        var (label, callback) = button;
        callback!();
        var text = new TextBlockElement(Content: label);
        var copy = text with { FontSize = 19, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var border = new BorderElement(Child: copy) { BorderThickness = 2, CornerRadius = 5 };
        border.Deconstruct(out var child);
        text.Deconstruct(out var content);
        var grid = new GridDefinition(columns: ["Auto", "2*", "12.5"], rows: ["*", "0"]);
        var (columns, rows) = grid;
        var result = new List<string>
        {
            $"{label}:{value.Current}:{content}:{ReferenceEquals(copy, child)}",
            $"{text.FontSize.HasValue}:{text.TextAlignment.HasValue}:{text.TextWrapping.HasValue}",
            $"{copy.FontSize}/{copy.TextAlignment}/{copy.TextWrapping}/{border.BorderThickness}/{border.CornerRadius}",
            string.Join(",", columns.Select(c => c.ToString())) + "|" + string.Join(",", rows.Select(r => r.ToString()))
        };
        try { _ = new GridDefinition(columns: ["bad"], rows: ["*"]); result.Add("accepted"); }
        catch (FormatException) { result.Add("invalid"); }
        return result.ToArray();
    }

    public static async Task<string[]> SearchAsync()
    {
        using var manager = new SearchApi.SearchManager<string>((query, _) =>
            query == "fail" ? throw new InvalidOperationException("broken") :
            Task.FromResult<IReadOnlyList<string>>(query == "empty" ? Array.Empty<string>() : new[] { query }), debounceMs: 1);
        var result = new List<string>();
        void Record() => result.Add($"{manager.State}:{string.Join(",", manager.Results)}:{manager.ErrorText ?? "-"}");
        async Task Query(string query, SearchApi.SearchState expected)
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Observe() { if (manager.State == expected) done.TrySetResult(); }
            manager.StateChanged += Observe;
            try
            {
                manager.Search(query);
                await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Record();
            }
            finally { manager.StateChanged -= Observe; }
        }
        Record();
        await Query("one", SearchApi.SearchState.Results);
        await Query("fail", SearchApi.SearchState.Error);
        await Query("two", SearchApi.SearchState.Results);
        await Query("empty", SearchApi.SearchState.Empty);
        await Query("", SearchApi.SearchState.Idle);
        await Query("three", SearchApi.SearchState.Results);
        manager.Cancel();
        Record();
        return result.ToArray();
    }
}
