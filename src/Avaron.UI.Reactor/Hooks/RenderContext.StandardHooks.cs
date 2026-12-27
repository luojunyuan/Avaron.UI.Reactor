using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Avaron.UI.Reactor;

/// <summary>
/// Hook overloads and framework independent interop hooks shared by the WPF
/// and WinUI ports. The implementation lives in a partial RenderContext so
/// these methods use the same slot checks and dispatching as the built-in
/// state, memo and effect hooks.
/// </summary>
public sealed partial class RenderContext
{
    // ---------------------------------------------------------------------
    // Typed dependency overloads
    // ---------------------------------------------------------------------

    public void UseEffect<T1>(Action effect, T1 d1) =>
        UseEffect(effect, dependencies: PackDependency(d1));

    public void UseEffect<T1, T2>(Action effect, T1 d1, T2 d2) =>
        UseEffect(effect, dependencies: new object?[] { d1, d2 });

    public void UseEffect<T1, T2, T3>(Action effect, T1 d1, T2 d2, T3 d3) =>
        UseEffect(effect, dependencies: new object?[] { d1, d2, d3 });

    public void UseEffect<T1>(Func<Action?> effectWithCleanup, T1 d1) =>
        UseEffect(effectWithCleanup, dependencies: PackDependency(d1));

    public void UseEffect<T1, T2>(Func<Action?> effectWithCleanup, T1 d1, T2 d2) =>
        UseEffect(effectWithCleanup, dependencies: new object?[] { d1, d2 });

    public void UseEffect<T1, T2, T3>(Func<Action?> effectWithCleanup, T1 d1, T2 d2, T3 d3) =>
        UseEffect(effectWithCleanup, dependencies: new object?[] { d1, d2, d3 });

    public T UseMemo<T, T1>(Func<T> factory, T1 d1) =>
        UseMemo(factory, dependencies: PackDependency(d1));

    public T UseMemo<T, T1, T2>(Func<T> factory, T1 d1, T2 d2) =>
        UseMemo(factory, dependencies: new object?[] { d1, d2 });

    public T UseMemo<T, T1, T2, T3>(Func<T> factory, T1 d1, T2 d2, T3 d3) =>
        UseMemo(factory, dependencies: new object?[] { d1, d2, d3 });

    public Action UseCallback<T1>(Action callback, T1 d1) =>
        UseCallback(callback, dependencies: PackDependency(d1));

    public Action UseCallback<T1, T2>(Action callback, T1 d1, T2 d2) =>
        UseCallback(callback, dependencies: new object?[] { d1, d2 });

    public Action UseCallback<T1, T2, T3>(Action callback, T1 d1, T2 d2, T3 d3) =>
        UseCallback(callback, dependencies: new object?[] { d1, d2, d3 });

    // ---------------------------------------------------------------------
    // Observable interop
    // ---------------------------------------------------------------------

    /// <summary>Re-renders when an INPC source raises PropertyChanged.</summary>
    public T UseObservable<T>(T source) where T : INotifyPropertyChanged
    {
        ArgumentNullException.ThrowIfNull(source);
        var (_, forceRender) = UseReducer(0, threadSafe: true);
        UseEffect(() =>
        {
            void OnChanged(object? _, PropertyChangedEventArgs __) =>
                forceRender(value => value + 1);

            source.PropertyChanged += OnChanged;
            return () => source.PropertyChanged -= OnChanged;
        }, source);
        return source;
    }

    /// <summary>
    /// Re-renders when <paramref name="propertyName"/> changes on an INPC
    /// source and returns the selected value for this render.
    /// </summary>
    public TProp UseObservableProperty<T, TProp>(
        T source,
        Func<T, TProp> selector,
        string propertyName)
        where T : INotifyPropertyChanged
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(propertyName);

        var (_, forceRender) = UseReducer(0, threadSafe: true);
        UseEffect(() =>
        {
            void OnChanged(object? _, PropertyChangedEventArgs args)
            {
                if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == propertyName)
                {
                    forceRender(value => value + 1);
                }
            }

            source.PropertyChanged += OnChanged;
            return () => source.PropertyChanged -= OnChanged;
        }, source, propertyName);
        return selector(source);
    }

    /// <summary>
    /// Re-renders for changes raised by any INPC object reachable through the
    /// public properties of <paramref name="source"/>.
    /// </summary>
    public T UseObservableTree<T>(T source) where T : INotifyPropertyChanged
    {
        ArgumentNullException.ThrowIfNull(source);
        var (_, forceRender) = UseReducer(0, threadSafe: true);
        var trackerRef = UseRef<ObservableTreeTracker?>(null);
        UseEffect(() =>
        {
            var tracker = new ObservableTreeTracker(() => forceRender(value => value + 1));
            trackerRef.Current = tracker;
            tracker.SyncSubscriptions(source);
            return () =>
            {
                tracker.Dispose();
                if (ReferenceEquals(trackerRef.Current, tracker))
                {
                    trackerRef.Current = null;
                }
            };
        }, source);
        return source;
    }

    /// <summary>Re-renders when an ObservableCollection changes.</summary>
    public IReadOnlyList<T> UseCollection<T>(ObservableCollection<T> collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        var (_, forceRender) = UseReducer(0, threadSafe: true);
        UseEffect(() =>
        {
            void OnChanged(object? _, NotifyCollectionChangedEventArgs __) =>
                forceRender(value => value + 1);

            collection.CollectionChanged += OnChanged;
            return () => collection.CollectionChanged -= OnChanged;
        }, collection);
        return collection;
    }

    /// <summary>
    /// Bridges a store with a snapshot getter and an unsubscribe-producing
    /// subscription method. A notification only renders when the snapshot
    /// actually changed according to <paramref name="comparer"/>.
    /// </summary>
    public TSnapshot UseExternalStore<TSnapshot>(
        Func<Action, Action> subscribe,
        Func<TSnapshot> getSnapshot,
        IEqualityComparer<TSnapshot>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(getSnapshot);

        var snapshot = getSnapshot();
        var effectiveComparer = comparer ?? EqualityComparer<TSnapshot>.Default;
        var stateRef = UseRef<ExternalStoreState<TSnapshot>?>(null);
        var (_, forceRender) = UseReducer(0, threadSafe: true);
        var state = stateRef.Current ??= new ExternalStoreState<TSnapshot>(
            snapshot,
            getSnapshot,
            effectiveComparer);

        lock (state.Gate)
        {
            state.Snapshot = snapshot;
            state.GetSnapshot = getSnapshot;
            state.Comparer = effectiveComparer;
        }

        UseEffect(() =>
        {
            void OnChanged()
            {
                bool changed;
                TSnapshot next;
                lock (state.Gate)
                {
                    next = state.GetSnapshot();
                    changed = !state.Comparer.Equals(state.Snapshot, next);
                    if (changed)
                    {
                        state.Snapshot = next;
                    }
                }

                if (changed)
                {
                    forceRender(value => value + 1);
                }
            }

            var unsubscribe = subscribe(OnChanged);
            OnChanged(); // close the render-to-subscribe race
            return unsubscribe;
        }, subscribe);

        return snapshot;
    }

    /// <summary>
    /// Like <see cref="UseState{T}"/>, but restores a value saved by a prior
    /// mount under the same key. The default application scope is process-wide
    /// and LRU bounded, matching the preview.19 contract.
    /// </summary>
    public (T Value, Action<T> Set) UsePersisted<T>(string key, T initialValue) =>
        UsePersisted(key, initialValue, PersistedScope.Application);

    /// <summary>Persisted state with an explicit host or application scope.</summary>
    public (T Value, Action<T> Set) UsePersisted<T>(
        string key,
        T initialValue,
        PersistedScope scope)
    {
        ArgumentNullException.ThrowIfNull(key);
        // ReactorHost provides its host-scoped cache through a context value.
        // Reading it unconditionally keeps this hook's slot shape stable even
        // when callers change the requested scope between renders.
        var host = UseContext(ReactorHost.HostContext);
        var stateRef = UseRef<PersistedHookState<T>?>(null);
        var state = stateRef.Current;
        // Keep one scope instance per hook slot. A host-less context cannot
        // discover its owning window, so Window falls back to an isolated
        // scope for this mount; Application remains shared process-wide.
        var resolvedScope = scope == PersistedScope.Window
            ? host?.WindowScope ?? (state is { ScopeKind: PersistedScope.Window, Key: var previousKey }
                && previousKey == key
                    ? state.Scope
                    : new WindowPersistedScope())
            : (IPersistedStateScope)ApplicationPersistedScope.Default;
        if (state is null || state.Key != key || state.ScopeKind != scope)
        {
            if (state is not null)
            {
                state.Save();
                state.DisposeScope();
            }

            var value = TryReadPersisted(resolvedScope, key, initialValue);
            state = new PersistedHookState<T>(key, scope, resolvedScope, value);
            stateRef.Current = state;
        }

        var (_, tick) = UseReducer(0, threadSafe: true);
        UseEffect(() => () => state.Save(), key, scope);
        return (state.Value, value => dispatch(() =>
        {
            if (_isDisposed || EqualityComparer<T>.Default.Equals(state.Value, value))
            {
                return;
            }

            state.Value = value;
            tick(current => current + 1);
        }));
    }

    private static T TryReadPersisted<T>(IPersistedStateScope scope, string key, T initialValue)
    {
        if (scope is ApplicationPersistedScope application &&
            application.TryGetValue(key, out var appValue) &&
            (appValue is T || appValue is null && default(T) is null))
        {
            return (T)appValue!;
        }

        if (scope is WindowPersistedScope window &&
            window.TryGetValue(key, out var windowValue) &&
            (windowValue is T || windowValue is null && default(T) is null))
        {
            return (T)windowValue!;
        }

        return initialValue;
    }

    // ---------------------------------------------------------------------
    // Previous/deferred/debounced values and callbacks
    // ---------------------------------------------------------------------

    /// <summary>Returns the value from the preceding render, or default initially.</summary>
    public T? UsePrevious<T>(T value)
    {
        var state = UseRef<PreviousValueState?>(null);
        var previous = state.Current is { HasValue: true }
            ? (T?)state.Current.Value
            : default;
        state.Current = new PreviousValueState(value);
        return previous;
    }

    /// <summary>Returns the value from the preceding render, or a supplied initial value.</summary>
    public T UsePrevious<T>(T value, T initialValue)
    {
        var state = UseRef<PreviousValueState?>(null);
        var previous = state.Current is { HasValue: true }
            ? (T)state.Current.Value!
            : initialValue;
        state.Current = new PreviousValueState(value);
        return previous;
    }

    /// <summary>
    /// Returns a value one render behind and updates it after the current
    /// render commits. A positive delay keeps the old value for that interval.
    /// </summary>
    public T UseDeferredValue<T>(T value) => UseDeferredValue(value, 0);

    public T UseDeferredValue<T>(T value, int delayMs)
    {
        var (deferred, setDeferred) = UseState(value);
        UseEffect(() =>
        {
            if (delayMs <= 0)
            {
                setDeferred(value);
                return null;
            }

            var cancellation = new CancellationTokenSource();
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delayMs, cancellation.Token).ConfigureAwait(false);
                    setDeferred(value);
                }
                catch (OperationCanceledException)
                {
                    // A newer value or unmount superseded this update.
                }
            });
            return () => cancellation.Cancel();
        }, value, delayMs);
        return deferred;
    }

    public T UseDeferredValue<T>(T value, TimeSpan delay) =>
        UseDeferredValue(value, delay <= TimeSpan.Zero
            ? 0
            : (int)Math.Min(int.MaxValue, Math.Ceiling(delay.TotalMilliseconds)));

    /// <summary>Alias for the value form of <see cref="UseDeferredValue{T}(T,int)"/>.</summary>
    public T UseDebounce<T>(T value, int delayMs) => UseDeferredValue(value, delayMs);

    public T UseDebounce<T>(T value, TimeSpan delay) => UseDeferredValue(value, delay);

    /// <summary>Returns a stable leading/trailing debounce callback.</summary>
    public Action UseDebounce(Action callback, int delayMs)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var callbackRef = UseRef<Action?>(null);
        var timerRef = UseRef<Timer?>(null);
        callbackRef.Current = callback;

        UseEffect(() => () =>
        {
            timerRef.Current?.Dispose();
            timerRef.Current = null;
        }, Array.Empty<object?>());

        return UseMemo<Action>(() =>
        {
            return () =>
            {
                timerRef.Current?.Dispose();
                timerRef.Current = new Timer(_ =>
                {
                    var action = callbackRef.Current;
                    if (action is not null)
                    {
                        dispatch(() => action());
                    }
                }, null, Math.Max(0, delayMs), Timeout.Infinite);
            };
        }, delayMs);
    }

    public Action UseDebounce(Action callback, TimeSpan delay) =>
        UseDebounce(callback, ToDelayMilliseconds(delay));

    /// <summary>Generic callback form of <see cref="UseDebounce(Action,int)"/>.</summary>
    public Action<T> UseDebounce<T>(Action<T> callback, int delayMs)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var callbackRef = UseRef<Action<T>?>(null);
        var argumentRef = UseRef<T>(default!);
        var timerRef = UseRef<Timer?>(null);
        callbackRef.Current = callback;

        UseEffect(() => () =>
        {
            timerRef.Current?.Dispose();
            timerRef.Current = null;
        }, Array.Empty<object?>());

        return UseMemo<Action<T>>(() => argument =>
        {
            argumentRef.Current = argument;
            timerRef.Current?.Dispose();
            timerRef.Current = new Timer(_ =>
            {
                var action = callbackRef.Current;
                if (action is not null)
                {
                    var latest = argumentRef.Current;
                    dispatch(() => action(latest));
                }
            }, null, Math.Max(0, delayMs), Timeout.Infinite);
        }, delayMs);
    }

    public Action<T> UseDebounce<T>(Action<T> callback, TimeSpan delay) =>
        UseDebounce(callback, ToDelayMilliseconds(delay));

    /// <summary>Common upstream recipe name for a debounced value.</summary>
    public T UseDebouncedValue<T>(T value, int delayMs) => UseDeferredValue(value, delayMs);

    // ---------------------------------------------------------------------
    // Cell memoization hooks
    // ---------------------------------------------------------------------

    public Element[] UseMemoCells<T>(
        IReadOnlyList<T> items,
        Func<T, int, Element> builder,
        params object?[] dependencies)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(dependencies);

        var stateRef = UseRef<MemoCellsState<T>?>(null);
        var previous = stateRef.Current;
        var dependenciesChanged = previous is null || !DepsEqual(previous.Dependencies, dependencies);
        if (!dependenciesChanged && previous!.Items.Length == items.Count &&
            ItemsEqual(items, previous.Items))
        {
            return previous.Children;
        }

        var children = new Element[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            children[index] = !dependenciesChanged && previous is not null &&
                index < previous.Items.Length && Equals(items[index], previous.Items[index])
                ? previous.Children[index]
                : builder(items[index], index);
        }

        stateRef.Current = new MemoCellsState<T>(Snapshot(items), children, Snapshot(dependencies));
        return children;
    }

    public Element[] UseMemoCellsByKey<T, TKey>(
        IReadOnlyList<T> items,
        Func<T, TKey> keySelector,
        Func<T, int, Element> builder,
        params object?[] dependencies)
        where T : notnull
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(dependencies);

        var stateRef = UseRef<MemoCellsByKeyState<T, TKey>?>(null);
        var previous = stateRef.Current;
        var dependenciesChanged = previous is null || !DepsEqual(previous.Dependencies, dependencies);
        var children = new Element[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (!dependenciesChanged && previous is not null &&
                previous.KeyToIndex.TryGetValue(keySelector(item), out var oldIndex) &&
                Equals(item, previous.Items[oldIndex]))
            {
                children[index] = previous.Children[oldIndex];
            }
            else
            {
                children[index] = builder(item, index);
            }
        }

        var itemSnapshot = Snapshot(items);
        var keyToIndex = new Dictionary<TKey, int>();
        for (var index = 0; index < itemSnapshot.Length; index++)
        {
            keyToIndex[keySelector(itemSnapshot[index])] = index;
        }

        stateRef.Current = new MemoCellsByKeyState<T, TKey>(
            itemSnapshot,
            children,
            Snapshot(dependencies),
            keyToIndex);
        return children;
    }

    public Element[] UseMemoCellsByIndex<T>(
        IReadOnlyList<T> items,
        IReadOnlyList<int> changedIndices,
        Func<T, int, Element> builder,
        params object?[] dependencies)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(changedIndices);
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(dependencies);

        var changed = changedIndices.ToArray();
        for (var index = 0; index < changed.Length; index++)
        {
            if ((uint)changed[index] >= (uint)items.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(changedIndices),
                    $"Index {changed[index]} is out of range for items list of length {items.Count}.");
            }
        }

        var distinct = changed.Distinct().ToArray();
        var stateRef = UseRef<MemoCellsByIndexState?>(null);
        var previous = stateRef.Current;
        var dependenciesChanged = previous is null || !DepsEqual(previous.Dependencies, dependencies);
        Element[] children;
        if (dependenciesChanged || previous!.Children.Length != items.Count)
        {
            children = new Element[items.Count];
            for (var index = 0; index < items.Count; index++)
            {
                children[index] = builder(items[index], index);
            }
        }
        else
        {
            children = new Element[items.Count];
            Array.Copy(previous.Children, children, items.Count);
            foreach (var index in distinct)
            {
                children[index] = builder(items[index], index);
            }
        }

        stateRef.Current = new MemoCellsByIndexState(children, Snapshot(dependencies));
        return children;
    }

    private static bool ItemsEqual<T>(IReadOnlyList<T> items, T[] previous)
    {
        for (var index = 0; index < items.Count; index++)
        {
            if (!Equals(items[index], previous[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static T[] Snapshot<T>(IReadOnlyList<T> values)
    {
        var copy = new T[values.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            copy[index] = values[index];
        }

        return copy;
    }

    private static object?[] Snapshot(IReadOnlyList<object?> values)
    {
        var copy = new object?[values.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            copy[index] = values[index];
        }

        return copy;
    }

    // A reference-type array passed as the lone generic dependency preserves
    // the historical params-array behavior: its elements are dependencies,
    // rather than one array reference. Value-type arrays remain one value.
    private static object?[] PackDependency<T>(T value)
    {
        if (typeof(T).IsArray &&
            typeof(object[]).IsAssignableFrom(typeof(T)) &&
            value is Array array)
        {
            var dependencies = new object?[array.Length];
            for (var index = 0; index < dependencies.Length; index++)
            {
                dependencies[index] = array.GetValue(index);
            }

            return dependencies;
        }

        return [value];
    }

    private static int ToDelayMilliseconds(TimeSpan delay) =>
        delay <= TimeSpan.Zero
            ? 0
            : (int)Math.Min(int.MaxValue, Math.Ceiling(delay.TotalMilliseconds));

    private sealed class ExternalStoreState<TSnapshot>(
        TSnapshot snapshot,
        Func<TSnapshot> getSnapshot,
        IEqualityComparer<TSnapshot> comparer)
    {
        public readonly object Gate = new();
        public TSnapshot Snapshot = snapshot;
        public Func<TSnapshot> GetSnapshot = getSnapshot;
        public IEqualityComparer<TSnapshot> Comparer = comparer;
    }

    private sealed class PersistedHookState<T>(
        string key,
        PersistedScope scopeKind,
        IPersistedStateScope scope,
        T value)
    {
        public string Key { get; } = key;
        public PersistedScope ScopeKind { get; } = scopeKind;
        public IPersistedStateScope Scope { get; } = scope;
        public T Value { get; set; } = value;

        public void Save() => Scope.Set(Key, Value);

        public void DisposeScope()
        {
            if (Scope is WindowPersistedScope window)
            {
                window.Dispose();
            }
        }
    }

    private sealed class PreviousValueState(object? value)
    {
        public bool HasValue { get; } = true;
        public object? Value { get; } = value;
    }

    private sealed record MemoCellsState<T>(T[] Items, Element[] Children, object?[] Dependencies);

    private sealed record MemoCellsByKeyState<T, TKey>(
        T[] Items,
        Element[] Children,
        object?[] Dependencies,
        Dictionary<TKey, int> KeyToIndex)
        where TKey : notnull;

    private sealed record MemoCellsByIndexState(Element[] Children, object?[] Dependencies);
}

/// <summary>Component shims for the framework independent hooks.</summary>
public abstract partial class Component
{
    protected void UseEffect<T1>(Action effect, T1 d1) => HookContext.UseEffect(effect, d1);
    protected void UseEffect<T1, T2>(Action effect, T1 d1, T2 d2) => HookContext.UseEffect(effect, d1, d2);
    protected void UseEffect<T1, T2, T3>(Action effect, T1 d1, T2 d2, T3 d3) => HookContext.UseEffect(effect, d1, d2, d3);
    protected void UseEffect<T1>(Func<Action?> effectWithCleanup, T1 d1) => HookContext.UseEffect(effectWithCleanup, d1);
    protected void UseEffect<T1, T2>(Func<Action?> effectWithCleanup, T1 d1, T2 d2) => HookContext.UseEffect(effectWithCleanup, d1, d2);
    protected void UseEffect<T1, T2, T3>(Func<Action?> effectWithCleanup, T1 d1, T2 d2, T3 d3) => HookContext.UseEffect(effectWithCleanup, d1, d2, d3);
    protected T UseMemo<T, T1>(Func<T> factory, T1 d1) => HookContext.UseMemo(factory, d1);
    protected T UseMemo<T, T1, T2>(Func<T> factory, T1 d1, T2 d2) => HookContext.UseMemo(factory, d1, d2);
    protected T UseMemo<T, T1, T2, T3>(Func<T> factory, T1 d1, T2 d2, T3 d3) => HookContext.UseMemo(factory, d1, d2, d3);
    protected Action UseCallback<T1>(Action callback, T1 d1) => HookContext.UseCallback(callback, d1);
    protected Action UseCallback<T1, T2>(Action callback, T1 d1, T2 d2) => HookContext.UseCallback(callback, d1, d2);
    protected Action UseCallback<T1, T2, T3>(Action callback, T1 d1, T2 d2, T3 d3) => HookContext.UseCallback(callback, d1, d2, d3);

    protected T UseObservable<T>(T source) where T : INotifyPropertyChanged => HookContext.UseObservable(source);
    protected T UseObservableTree<T>(T source) where T : INotifyPropertyChanged => HookContext.UseObservableTree(source);
    protected TProp UseObservableProperty<T, TProp>(T source, Func<T, TProp> selector, string propertyName)
        where T : INotifyPropertyChanged => HookContext.UseObservableProperty(source, selector, propertyName);
    protected IReadOnlyList<T> UseCollection<T>(ObservableCollection<T> collection) => HookContext.UseCollection(collection);
    protected TSnapshot UseExternalStore<TSnapshot>(Func<Action, Action> subscribe, Func<TSnapshot> getSnapshot, IEqualityComparer<TSnapshot>? comparer = null) =>
        HookContext.UseExternalStore(subscribe, getSnapshot, comparer);
    protected (T Value, Action<T> Set) UsePersisted<T>(string key, T initialValue) => HookContext.UsePersisted(key, initialValue);
    protected (T Value, Action<T> Set) UsePersisted<T>(string key, T initialValue, PersistedScope scope) => HookContext.UsePersisted(key, initialValue, scope);

    protected T? UsePrevious<T>(T value) => HookContext.UsePrevious(value);
    protected T UsePrevious<T>(T value, T initialValue) => HookContext.UsePrevious(value, initialValue);
    protected T UseDeferredValue<T>(T value) => HookContext.UseDeferredValue(value);
    protected T UseDeferredValue<T>(T value, int delayMs) => HookContext.UseDeferredValue(value, delayMs);
    protected T UseDeferredValue<T>(T value, TimeSpan delay) => HookContext.UseDeferredValue(value, delay);
    protected T UseDebounce<T>(T value, int delayMs) => HookContext.UseDebounce(value, delayMs);
    protected T UseDebounce<T>(T value, TimeSpan delay) => HookContext.UseDebounce(value, delay);
    protected Action UseDebounce(Action callback, int delayMs) => HookContext.UseDebounce(callback, delayMs);
    protected Action UseDebounce(Action callback, TimeSpan delay) => HookContext.UseDebounce(callback, delay);
    protected Action<T> UseDebounce<T>(Action<T> callback, int delayMs) => HookContext.UseDebounce(callback, delayMs);
    protected Action<T> UseDebounce<T>(Action<T> callback, TimeSpan delay) => HookContext.UseDebounce(callback, delay);
    protected T UseDebouncedValue<T>(T value, int delayMs) => HookContext.UseDebouncedValue(value, delayMs);

    protected Element[] UseMemoCells<T>(IReadOnlyList<T> items, Func<T, int, Element> builder, params object?[] dependencies)
        where T : notnull => HookContext.UseMemoCells(items, builder, dependencies);
    protected Element[] UseMemoCellsByKey<T, TKey>(IReadOnlyList<T> items, Func<T, TKey> keySelector, Func<T, int, Element> builder, params object?[] dependencies)
        where T : notnull where TKey : notnull => HookContext.UseMemoCellsByKey(items, keySelector, builder, dependencies);
    protected Element[] UseMemoCellsByIndex<T>(IReadOnlyList<T> items, IReadOnlyList<int> changedIndices, Func<T, int, Element> builder, params object?[] dependencies)
        where T : notnull => HookContext.UseMemoCellsByIndex(items, changedIndices, builder, dependencies);
}

/// <summary>A minimal INPC value cell that pairs naturally with UseObservable.</summary>
public sealed class Observable<T> : INotifyPropertyChanged
{
    private T _value;

    public Observable() : this(default!) { }

    public Observable(T initial) => _value = initial;

    public T Value
    {
        get => _value;
        set
        {
            if (EqualityComparer<T>.Default.Equals(_value, value))
            {
                return;
            }

            _value = value;
            PropertyChanged?.Invoke(this, ValueChangedArgs);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public override string ToString() => _value?.ToString() ?? string.Empty;

    public static implicit operator T(Observable<T> cell) => cell._value;

    private static readonly PropertyChangedEventArgs ValueChangedArgs = new(nameof(Value));
}
