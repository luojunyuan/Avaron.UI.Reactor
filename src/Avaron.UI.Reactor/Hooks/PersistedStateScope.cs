namespace Avaron.UI.Reactor;

/// <summary>Lifetime selector for <see cref="RenderContext.UsePersisted{T}"/>.</summary>
public enum PersistedScope
{
    /// <summary>Host/window lifetime. A host-less context falls back to Application.</summary>
    Window,

    /// <summary>Process lifetime shared by all hosts in this process.</summary>
    Application,
}

/// <summary>Keyed storage used by the persisted-state hook.</summary>
public interface IPersistedStateScope : IDisposable
{
    int Capacity { get; }
    int Count { get; }
    bool TryGet<T>(string key, out T value);
    void Set<T>(string key, T value);
    void Remove(string key);
}

/// <summary>
/// Process-wide persisted-state scope. Values survive component and host
/// unmounts and are bounded by an LRU cache, matching preview.19 semantics.
/// </summary>
public sealed class ApplicationPersistedScope : IPersistedStateScope
{
    public const int DefaultCapacity = 4096;
    public static ApplicationPersistedScope Default { get; } = new(DefaultCapacity);

    private readonly LruPersistedStore _store;
    private bool _disposed;

    public ApplicationPersistedScope() : this(DefaultCapacity) { }

    public ApplicationPersistedScope(int capacity)
    {
        _store = new LruPersistedStore(capacity);
    }

    public int Capacity => _store.Capacity;
    public int Count => _store.Count;

    public bool TryGet<T>(string key, out T value)
    {
        if (!_disposed && _store.TryGet(key, out var boxed) && boxed is T typed)
        {
            value = typed;
            return true;
        }

        value = default!;
        return false;
    }

    internal bool TryGetValue(string key, out object? value)
    {
        if (_disposed)
        {
            value = null;
            return false;
        }

        return _store.TryGet(key, out value);
    }

    public void Set<T>(string key, T value)
    {
        if (!_disposed)
        {
            _store.Set(key, value);
        }
    }

    public void Remove(string key)
    {
        if (!_disposed)
        {
            _store.Remove(key);
        }
    }

    public int Trim(int targetCount) => _disposed ? 0 : _store.Trim(targetCount);

    public int ApplyMemoryPressureTrim() => Trim(Math.Max(0, Capacity / 4));

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _store.Clear();
    }
}

/// <summary>Host-scoped persisted-state cache for callers that need isolation.</summary>
public sealed class WindowPersistedScope : IPersistedStateScope
{
    public const int DefaultCapacity = 1024;

    private readonly LruPersistedStore _store;
    private bool _disposed;

    public WindowPersistedScope() : this(DefaultCapacity) { }

    public WindowPersistedScope(int capacity)
    {
        _store = new LruPersistedStore(capacity);
    }

    public int Capacity => _store.Capacity;
    public int Count => _store.Count;

    public bool TryGet<T>(string key, out T value)
    {
        if (!_disposed && _store.TryGet(key, out var boxed) && boxed is T typed)
        {
            value = typed;
            return true;
        }

        value = default!;
        return false;
    }

    internal bool TryGetValue(string key, out object? value)
    {
        if (_disposed)
        {
            value = null;
            return false;
        }

        return _store.TryGet(key, out value);
    }

    public void Set<T>(string key, T value)
    {
        if (!_disposed)
        {
            _store.Set(key, value);
        }
    }

    public void Remove(string key)
    {
        if (!_disposed)
        {
            _store.Remove(key);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _store.Clear();
    }
}

internal sealed class LruPersistedStore
{
    private readonly object _gate = new();
    private readonly int _capacity;
    private readonly Dictionary<string, LinkedListNode<Entry>> _entries = [];
    private readonly LinkedList<Entry> _order = [];

    public LruPersistedStore(int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
    }

    public int Capacity => _capacity;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    public bool TryGet(string key, out object? value)
    {
        ValidateKey(key);
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var node))
            {
                value = null;
                return false;
            }

            _order.Remove(node);
            _order.AddLast(node);
            value = node.Value.Value;
            return true;
        }
    }

    public void Set(string key, object? value)
    {
        ValidateKey(key);
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var existing))
            {
                existing.Value = new Entry(key, value);
                _order.Remove(existing);
                _order.AddLast(existing);
                return;
            }

            while (_entries.Count >= _capacity && _order.First is { } oldest)
            {
                _entries.Remove(oldest.Value.Key);
                _order.RemoveFirst();
            }

            var node = _order.AddLast(new Entry(key, value));
            _entries[key] = node;
        }
    }

    public void Remove(string key)
    {
        ValidateKey(key);
        lock (_gate)
        {
            if (_entries.Remove(key, out var node))
            {
                _order.Remove(node);
            }
        }
    }

    public int Trim(int targetCount)
    {
        targetCount = Math.Max(0, targetCount);
        var removed = 0;
        lock (_gate)
        {
            while (_entries.Count > targetCount && _order.First is { } oldest)
            {
                _entries.Remove(oldest.Value.Key);
                _order.RemoveFirst();
                removed++;
            }
        }

        return removed;
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            _order.Clear();
        }
    }

    private static void ValidateKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Persisted-state key must be non-empty.", nameof(key));
        }

        if (key.Length > 256)
        {
            throw new ArgumentException("Persisted-state key length exceeds 256 characters.", nameof(key));
        }
    }

    private readonly record struct Entry(string Key, object? Value);
}
