namespace Avaron.UI.Reactor;

/// <summary>
/// Collects field messages and edit state for a form or component subtree.
/// All mutation and query methods are synchronized and Changed is raised after a
/// real state change.
/// </summary>
public sealed class ValidationContext
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Dictionary<string, List<ValidationMessage>>> _owned = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ValidationMessage>> _external = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _producerStamps = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Field, string Producer), long> _stamps = new();
    private readonly Dictionary<(string Field, string Producer), int> _asyncGenerations = new();
    private readonly HashSet<string> _registered = new(StringComparer.Ordinal);
    private readonly HashSet<string> _touched = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object?> _initial = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object?> _current = new(StringComparer.Ordinal);
    private long _ticket;
    private int _asyncTicket;
    private int _version;
    private bool _submitAttempted;
    private Action? _changed;

    /// <summary>Raised after a mutation changes observable state.</summary>
    public event Action? Changed
    {
        add { lock (_gate) _changed += value; }
        remove { lock (_gate) _changed -= value; }
    }

    public int Version { get { lock (_gate) return _version; } }
    public bool SubmitAttempted { get { lock (_gate) return _submitAttempted; } }

    public IReadOnlySet<string> RegisteredFields
    {
        get { lock (_gate) return new HashSet<string>(_registered, StringComparer.Ordinal); }
    }

    public IReadOnlyList<string> InvalidFields
    {
        get
        {
            lock (_gate)
            {
                var fields = new List<string>();
                foreach (var fieldName in _owned.Keys)
                    if (HasErrorLocked(fieldName)) fields.Add(fieldName);
                foreach (var fieldName in _external.Keys)
                    if (!_owned.ContainsKey(fieldName) && HasErrorLocked(fieldName)) fields.Add(fieldName);
                return fields;
            }
        }
    }

    public void RegisterField(string field)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        Mutate(() => _registered.Add(field));
    }

    public void Add(string field, string text, Severity severity = Severity.Error) =>
        Add(new ValidationMessage(field, text, severity));

    public void Add(ValidationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.Field);
        var producer = $"direct:{Guid.NewGuid():N}";
        Mutate(() =>
        {
            SetOwnedLocked(message.Field, producer, [message]);
            return true;
        });
    }

    public void AddExternal(string field, string text, Severity severity = Severity.Error) =>
        AddExternal(new ValidationMessage(field, text, severity));

    public void AddExternal(ValidationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.Field);
        Mutate(() =>
        {
            if (!_external.TryGetValue(message.Field, out var list))
                _external[message.Field] = list = [];
            list.Add(message);
            return true;
        });
    }

    public void Clear(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        Mutate(() =>
        {
            var changed = ClearInternalLocked(field);
            changed |= _external.Remove(field);
            InvalidateAsyncLocked(field);
            return changed;
        });
    }

    internal void ClearInternal(string field) => Mutate(() => ClearInternalLocked(field));

    public void ClearExternal(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        Mutate(() => _external.Remove(field));
    }

    public void ClearAll()
    {
        Mutate(() =>
        {
            var changed = _owned.Count != 0 || _external.Count != 0 || _asyncGenerations.Count != 0;
            _owned.Clear();
            _external.Clear();
            _asyncGenerations.Clear();
            _stamps.Clear();
            return changed;
        });
    }

    public IReadOnlyList<ValidationMessage> GetMessages(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        lock (_gate) return GetMessagesLocked(field);
    }

    public IReadOnlyList<ValidationMessage> GetAllMessages()
    {
        lock (_gate)
        {
            var result = new List<ValidationMessage>();
            foreach (var field in _owned.Keys)
                result.AddRange(GetMessagesLocked(field));
            foreach (var field in _external.Keys)
                if (!_owned.ContainsKey(field)) result.AddRange(GetMessagesLocked(field));
            return result;
        }
    }

    public bool HasError(string field)
    {
        lock (_gate) return GetMessagesLocked(field).Any(static m => m.Severity == Severity.Error);
    }

    public bool HasMessages(string field)
    {
        lock (_gate) return GetMessagesLocked(field).Count != 0;
    }

    public Severity? HighestSeverity(string field)
    {
        lock (_gate)
        {
            var messages = GetMessagesLocked(field);
            if (messages.Count == 0) return null;
            return messages.Max(static m => m.Severity);
        }
    }

    public bool IsValid()
    {
        lock (_gate) return !_owned.Values.SelectMany(static x => x.Values).SelectMany(static x => x)
            .Concat(_external.Values.SelectMany(static x => x))
            .Any(static m => m.Severity == Severity.Error);
    }

    public bool IsTouched(string field)
    {
        lock (_gate) return _touched.Contains(field);
    }

    public void MarkTouched(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        Mutate(() => _touched.Add(field));
    }

    public void MarkAllTouched()
    {
        Mutate(() =>
        {
            var changed = !_submitAttempted || _registered.Any(f => !_touched.Contains(f));
            _submitAttempted = true;
            foreach (var field in _registered) _touched.Add(field);
            return changed;
        });
    }

    public bool IsDirty(string field)
    {
        lock (_gate) return IsDirtyLocked(field);
    }

    public bool IsDirty()
    {
        lock (_gate) return _registered.Any(IsDirtyLocked);
    }

    public void SetInitialValue(string field, object? value)
    {
        ArgumentNullException.ThrowIfNull(field);
        Mutate(() =>
        {
            var registered = RegisterFieldLocked(field);
            if (_initial.ContainsKey(field)) return registered;
            _initial[field] = value;
            if (!_current.ContainsKey(field)) _current[field] = value;
            return true;
        });
    }

    public void NotifyValueChanged(string field, object? value)
    {
        ArgumentNullException.ThrowIfNull(field);
        Mutate(() =>
        {
            var wasRegistered = RegisterFieldLocked(field);
            var moved = !_current.TryGetValue(field, out var old) || !Equals(old, value);
            if (!moved) return wasRegistered;
            _current[field] = value;
            var changed = wasRegistered || moved;
            changed |= _external.Remove(field);
            changed |= InvalidateAsyncLocked(field);
            return changed;
        });
    }

    public object? Reset(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        object? value = null;
        Mutate(() =>
        {
            var existed = _registered.Contains(field) || _initial.ContainsKey(field) ||
                          _current.ContainsKey(field) || _owned.ContainsKey(field) || _external.ContainsKey(field) ||
                          _touched.Contains(field);
            _initial.TryGetValue(field, out value);
            var changed = existed && _current.TryGetValue(field, out var current) && !Equals(current, value);
            if (changed) _current[field] = value;
            changed |= _touched.Remove(field);
            changed |= ClearInternalLocked(field);
            changed |= _external.Remove(field);
            changed |= InvalidateAsyncLocked(field);
            return changed;
        });
        return value;
    }

    public IReadOnlyDictionary<string, object?> ResetAll()
    {
        Dictionary<string, object?> result;
        lock (_gate) result = new(_initial, StringComparer.Ordinal);
        Mutate(() =>
        {
            var changed = _touched.Count != 0 || _owned.Count != 0 || _external.Count != 0 || _submitAttempted;
            foreach (var (field, value) in _initial) _current[field] = value;
            _touched.Clear();
            _owned.Clear();
            _external.Clear();
            _asyncGenerations.Clear();
            _submitAttempted = false;
            return changed;
        });
        return result;
    }

    internal const string SyncProducer = "sync";
    internal const string AsyncProducer = "async";

    internal void ApplyValidation(string field, object? value, IReadOnlyList<ValidationMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(field);
        Mutate(() =>
        {
            var changed = RegisterFieldLocked(field);
            if (!_initial.ContainsKey(field)) _initial[field] = value;
            if (!_current.TryGetValue(field, out var old) || !Equals(old, value))
            {
                _current[field] = value;
                changed = true;
                changed |= _external.Remove(field);
                changed |= InvalidateAsyncLocked(field);
            }
            changed |= SetOwnedLocked(field, SyncProducer, messages);
            return changed;
        });
    }

    internal void ApplyOwned(string field, string producer, IReadOnlyList<ValidationMessage> messages)
    {
        Mutate(() => SetOwnedLocked(field, producer, messages));
    }

    internal int BeginAsyncValidation(string field) => BeginAsyncProducer(field, AsyncProducer);

    internal int BeginAsyncProducer(string field, string producer)
    {
        lock (_gate)
        {
            var token = ++_asyncTicket;
            _asyncGenerations[(field, producer)] = token;
            return token;
        }
    }

    internal void ApplyAsyncValidation(string field, int generation, IReadOnlyList<ValidationMessage> messages) =>
        ApplyAsyncOwned(field, AsyncProducer, generation, messages);

    internal void ApplyAsyncOwned(string field, string producer, int generation, IReadOnlyList<ValidationMessage> messages)
    {
        Mutate(() =>
        {
            if (!_asyncGenerations.TryGetValue((field, producer), out var current) || current != generation)
                return false;
            return SetOwnedLocked(field, producer, messages);
        });
    }

    internal void ClearAsyncGeneration(string field, string producer)
    {
        lock (_gate) _asyncGenerations.Remove((field, producer));
    }

    internal long GetProducerStamp(string field, string producer)
    {
        lock (_gate) return _stamps.GetValueOrDefault((field, producer));
    }

    internal void RetireProducer(string field, string producer) => Mutate(() =>
    {
        var changed = SetOwnedLocked(field, producer, []);
        _asyncGenerations.Remove((field, producer));
        return changed;
    });

    internal void RetireProducer(string field, string producer, long expectedStamp) => Mutate(() =>
    {
        if (expectedStamp != 0 && _stamps.GetValueOrDefault((field, producer)) != expectedStamp)
            return false;
        var changed = SetOwnedLocked(field, producer, []);
        _asyncGenerations.Remove((field, producer));
        return changed;
    });

    private bool RegisterFieldLocked(string field) => _registered.Add(field);

    private bool ClearInternalLocked(string field)
    {
        var had = _owned.TryGetValue(field, out var owned) && owned.Values.Any(list => list.Count != 0);
        _owned.Remove(field);
        foreach (var key in _stamps.Keys.Where(k => k.Field == field).ToArray())
            _stamps.Remove(key);
        return had;
    }

    private bool InvalidateAsyncLocked(string field)
    {
        var keys = _asyncGenerations.Keys.Where(k => k.Field == field).ToArray();
        var changed = keys.Length != 0;
        foreach (var key in keys) _asyncGenerations.Remove(key);
        if (_owned.TryGetValue(field, out var owned))
        {
            foreach (var key in keys)
                changed |= owned.Remove(key.Producer);
            if (owned.Count == 0) _owned.Remove(field);
        }
        return changed;
    }

    private bool SetOwnedLocked(string field, string producer, IReadOnlyList<ValidationMessage> messages)
    {
        if (!_owned.TryGetValue(field, out var byProducer))
            _owned[field] = byProducer = new(StringComparer.Ordinal);
        var normalized = messages.Select(m => m with { Field = field }).ToList();
        byProducer.TryGetValue(producer, out var old);
        var changed = !Same(old, normalized);
        byProducer[producer] = normalized;
        if (byProducer.Count == 0) _owned.Remove(field);
        _stamps[(field, producer)] = ++_ticket;
        return changed;
    }

    private static bool Same(IReadOnlyList<ValidationMessage>? a, IReadOnlyList<ValidationMessage> b)
    {
        if (a is null || a.Count != b.Count) return false;
        for (var i = 0; i < b.Count; i++) if (a[i] != b[i]) return false;
        return true;
    }

    private List<ValidationMessage> GetMessagesLocked(string field)
    {
        var result = new List<ValidationMessage>();
        if (_owned.TryGetValue(field, out var owned))
            foreach (var list in owned.Values) result.AddRange(list);
        if (_external.TryGetValue(field, out var external)) result.AddRange(external);
        return result;
    }

    private bool HasErrorLocked(string field) => GetMessagesLocked(field).Any(static m => m.Severity == Severity.Error);
    private bool IsDirtyLocked(string field) =>
        _initial.TryGetValue(field, out var initial) && _current.TryGetValue(field, out var current) && !Equals(initial, current);

    private bool Mutate(Func<bool> action)
    {
        Action? changed;
        bool didChange;
        lock (_gate)
        {
            didChange = action();
            if (!didChange) return false;
            _version++;
            changed = _changed;
        }
        changed?.Invoke();
        return true;
    }
}
