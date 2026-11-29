namespace Avaron.UI.Reactor.Gallery;

internal sealed record GalleryDemoChange(string Key, object? Value);

internal sealed class GalleryDemoState
{
    private readonly IReadOnlyDictionary<string, object?> _values;

    private GalleryDemoState(IReadOnlyDictionary<string, object?> values) => _values = values;

    public static GalleryDemoState Empty { get; } = new(new Dictionary<string, object?>(StringComparer.Ordinal));

    public T Get<T>(string pageName, string key, T fallback)
    {
        var compositeKey = CreateKey(pageName, key);
        return _values.TryGetValue(compositeKey, out var value) && value is T typedValue
            ? typedValue
            : fallback;
    }

    public GalleryDemoState Set(string pageName, string key, object? value)
    {
        var next = new Dictionary<string, object?>(_values, StringComparer.Ordinal)
        {
            [CreateKey(pageName, key)] = value
        };
        return new GalleryDemoState(next);
    }

    private static string CreateKey(string pageName, string key) => pageName + "\0" + key;
}
