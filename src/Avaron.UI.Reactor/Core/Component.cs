namespace Avaron.UI.Reactor;

/// <summary>Base type for a stateful component that returns an immutable element tree.</summary>
public abstract partial class Component
{
    private RenderContext? _context;

    /// <summary>Describes this component's UI. Hooks must be called in the same order on every render.</summary>
    public abstract Element Render();

    /// <summary>
    /// Controls whether a propless component renders again when its parent produces
    /// the component element. Components normally update from their own state; return
    /// <see langword="true"/> to opt into parent driven renders.
    /// </summary>
    protected internal virtual bool ShouldUpdate() => false;

    /// <summary>Creates persistent state that requests a render when its setter changes the value.</summary>
    protected (T Value, Action<T> Set) UseState<T>(T initialValue, bool threadSafe = false) =>
        Hooks.UseState(initialValue, threadSafe);

    /// <summary>Creates state that can be updated from its current value.</summary>
    protected (T Value, Action<Func<T, T>> Update) UseReducer<T>(T initialValue, bool threadSafe = false) =>
        Hooks.UseReducer(initialValue, threadSafe);

    /// <summary>Creates state updated by a reducer function and dispatched actions.</summary>
    protected (TState Value, Action<TAction> Dispatch) UseReducer<TState, TAction>(
        Func<TState, TAction, TState> reducer,
        TState initialValue,
        bool threadSafe = false) =>
        Hooks.UseReducer(reducer, initialValue, threadSafe);

    /// <summary>Runs an effect after the WPF tree is committed, whenever its dependencies change.</summary>
    protected void UseEffect(Action effect, params object?[] dependencies) =>
        Hooks.UseEffect(effect, dependencies);

    /// <summary>Runs an effect after commit and invokes its returned cleanup before the next effect or unmount.</summary>
    protected void UseEffect(Func<Action?> effectWithCleanup, params object?[] dependencies) =>
        Hooks.UseEffect(effectWithCleanup, dependencies);

    /// <summary>Computes a value again only when one of the dependencies changes.</summary>
    protected T UseMemo<T>(Func<T> factory, params object?[] dependencies) =>
        Hooks.UseMemo(factory, dependencies);

    /// <summary>Returns a stable callback until one of its dependencies changes.</summary>
    protected Action UseCallback(Action callback, params object?[] dependencies) =>
        Hooks.UseCallback(callback, dependencies);

    /// <summary>Returns a stable mutable reference that does not request a render when changed.</summary>
    protected Ref<T> UseRef<T>(T initialValue = default!) => Hooks.UseRef(initialValue);

    /// <summary>Reads the current value for a context, or its default when no value is provided.</summary>
    protected T UseContext<T>(Context<T> context) => Hooks.UseContext(context);

    /// <summary>
    /// Starts an asynchronous request after the current WPF tree is committed and
    /// restarts it when one of <paramref name="dependencies"/> changes.
    /// </summary>
    protected AsyncValue<T> UseResource<T>(
        Func<CancellationToken, Task<T>> fetcher,
        params object?[] dependencies) => Hooks.UseResource(fetcher, dependencies, ResourceOptions.Default);

    /// <summary>Reads an asynchronous resource with explicit cache and retry behavior.</summary>
    protected AsyncValue<T> UseResource<T>(
        Func<CancellationToken, Task<T>> fetcher,
        ResourceOptions options,
        params object?[] dependencies) => Hooks.UseResource(fetcher, dependencies, options);

    /// <summary>Convenience overload for requests that do not need cancellation.</summary>
    protected AsyncValue<T> UseResource<T>(Func<Task<T>> fetcher, params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(fetcher);
        return Hooks.UseResource(_ => fetcher(), dependencies, ResourceOptions.Default);
    }

    /// <summary>Convenience overload for a resource fetcher that does not need cancellation.</summary>
    protected AsyncValue<T> UseResource<T>(
        Func<Task<T>> fetcher,
        ResourceOptions options,
        params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(fetcher);
        return Hooks.UseResource(_ => fetcher(), dependencies, options);
    }

    /// <summary>Creates a pull-based resource that fetches pages as a view requests them.</summary>
    protected InfiniteResource<TItem> UseInfiniteResource<TItem, TCursor>(
        Func<TCursor?, CancellationToken, Task<Page<TItem, TCursor>>> fetchPage,
        object[] dependencies,
        InfiniteResourceOptions? options = null,
        IHookDispatcher? dispatcher = null) =>
        Hooks.UseInfiniteResource(fetchPage, dependencies, options, dispatcher);

    /// <summary>Connects an <see cref="Data.IDataSource{TItem}"/> to the infinite paging hook.</summary>
    protected InfiniteResource<TItem> UseDataSource<TItem>(
        Data.IDataSource<TItem> source,
        Data.DataRequest request,
        InfiniteResourceOptions? options = null,
        IHookDispatcher? dispatcher = null) =>
        Data.DataSourceResourceExtensions.UseDataSource(Hooks, source, request, options, dispatcher);

    /// <summary>Creates an imperative async mutation. Invoke the returned delegate from an event handler.</summary>
    protected (MutationValue<TResult> Value, Func<TInput, Task<TResult>> Mutate) UseMutation<TInput, TResult>(
        Func<TInput, CancellationToken, Task<TResult>> mutation) => Hooks.UseMutation(mutation);

    internal void Attach(RenderContext context)
    {
        if (_context is not null)
        {
            throw new InvalidOperationException("A component instance can only be mounted in one ReactorHost at a time.");
        }

        _context = context;
    }

    internal void Detach() => _context = null;

    private RenderContext Hooks => _context ??
        throw new InvalidOperationException("Hooks can only be called while the component is mounted.");
}

/// <summary>A component that receives typed props from its parent element.</summary>
public abstract class Component<TProps> : Component, IPropsComponent
{
    public TProps Props { get; internal set; } = default!;

    /// <summary>Controls whether a props update should render this instance.</summary>
    protected internal virtual bool ShouldUpdate(TProps? oldProps, TProps? newProps) =>
        !EqualityComparer<TProps?>.Default.Equals(oldProps, newProps);

    bool IPropsComponent.SetProps(object? props, bool first)
    {
        var oldValue = Props;
        Props = props is null ? default! : (TProps)props;
        return first || ShouldUpdate(oldValue, Props);
    }
}

internal interface IPropsComponent
{
    bool SetProps(object? props, bool first);
}

internal sealed class RenderContext(Action<Action> dispatch, Action requestRender) : IDisposable
{
    private readonly List<IHookSlot> _slots = [];
    private readonly Dictionary<object, object?> _contextValues = new(ReferenceEqualityComparer.Instance);
    private int _nextSlot;
    private int? _expectedHookCount;
    private bool _isRendering;
    private bool _isDisposed;

    public void BeginRender()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_isRendering)
        {
            throw new InvalidOperationException("A component render is already in progress.");
        }

        _nextSlot = 0;
        _isRendering = true;
    }

    public void EndRender()
    {
        _isRendering = false;
        if (_expectedHookCount is int expectedHookCount && _nextSlot != expectedHookCount)
        {
            throw new InvalidOperationException(
                $"Component hook order changed: this render used {_nextSlot} hook(s), but previous renders used {expectedHookCount}.");
        }

        _expectedHookCount ??= _nextSlot;
    }

    public void AbortRender() => _isRendering = false;

    public (T Value, Action<T> Set) UseState<T>(T initialValue, bool threadSafe = false)
    {
        _ = threadSafe; // All writes are dispatched through the WPF host's dispatcher.
        var slot = GetSlot<StateSlot<T>>(() => new StateSlot<T>(initialValue));
        return (slot.Value, value => dispatch(() =>
        {
            if (_isDisposed || EqualityComparer<T>.Default.Equals(slot.Value, value))
            {
                return;
            }

            slot.Value = value;
            requestRender();
        }));
    }

    public (T Value, Action<Func<T, T>> Update) UseReducer<T>(T initialValue, bool threadSafe = false)
    {
        _ = threadSafe;
        var slot = GetSlot<StateSlot<T>>(() => new StateSlot<T>(initialValue));
        return (slot.Value, update => dispatch(() =>
        {
            if (_isDisposed)
            {
                return;
            }

            var value = update(slot.Value);
            if (EqualityComparer<T>.Default.Equals(slot.Value, value))
            {
                return;
            }

            slot.Value = value;
            requestRender();
        }));
    }

    public (TState Value, Action<TAction> Dispatch) UseReducer<TState, TAction>(
        Func<TState, TAction, TState> reducer,
        TState initialValue,
        bool threadSafe = false)
    {
        ArgumentNullException.ThrowIfNull(reducer);
        _ = threadSafe;
        var slot = GetSlot<StateSlot<TState>>(() => new StateSlot<TState>(initialValue));
        return (slot.Value, action => dispatch(() =>
        {
            if (_isDisposed)
            {
                return;
            }

            var value = reducer(slot.Value, action);
            if (EqualityComparer<TState>.Default.Equals(slot.Value, value))
            {
                return;
            }

            slot.Value = value;
            requestRender();
        }));
    }

    public T UseMemo<T>(Func<T> factory, params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var slot = GetSlot<MemoSlot>(() => new MemoSlot());
        if (!slot.IsInitialized || !DependenciesEqual(slot.Dependencies, dependencies))
        {
            slot.Value = factory();
            slot.ValueType = typeof(T);
            slot.Dependencies = dependencies.ToArray();
            slot.IsInitialized = true;
        }
        else if (slot.ValueType != typeof(T))
        {
            throw new InvalidOperationException("The memo value type at this hook position changed between renders.");
        }

        return (T)slot.Value!;
    }

    public Action UseCallback(Action callback, params object?[] dependencies) =>
        UseMemo(() => callback, dependencies);

    public Ref<T> UseRef<T>(T initialValue = default!) =>
        GetSlot<RefSlot<T>>(() => new RefSlot<T>(new Ref<T>(initialValue))).Value;

    public void UseEffect(Action effect, params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(effect);
        UseEffect(() =>
        {
            effect();
            return null;
        }, dependencies);
    }

    public void UseEffect(Func<Action?> effectWithCleanup, params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(effectWithCleanup);
        var slot = GetSlot<EffectSlot>(() => new EffectSlot());
        if (!slot.IsInitialized || !DependenciesEqual(slot.Dependencies, dependencies))
        {
            slot.Dependencies = dependencies.ToArray();
            slot.Effect = effectWithCleanup;
            slot.IsPending = true;
            slot.IsInitialized = true;
        }
    }

    public T UseContext<T>(Context<T> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        GetSlot<ContextSlot>(() => new ContextSlot()).Key = context;
        return _contextValues.TryGetValue(context, out var value) ? (T)value! : context.DefaultValue;
    }

    public AsyncValue<T> UseResource<T>(
        Func<CancellationToken, Task<T>> fetcher,
        object?[] dependencies,
        ResourceOptions options)
    {
        ArgumentNullException.ThrowIfNull(fetcher);
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        var cache = UseContext(AppContexts.QueryCache);
        var pendingScope = UseContext(AppContexts.PendingScope);
        var slot = GetSlot<ResourceSlot<T>>(() => new ResourceSlot<T>());
        slot.Configure(fetcher, dependencies, options, cache, pendingScope, requestRender);
        return slot.Value;
    }

    public (MutationValue<TResult> Value, Func<TInput, Task<TResult>> Mutate) UseMutation<TInput, TResult>(
        Func<TInput, CancellationToken, Task<TResult>> mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        var slot = GetSlot<MutationSlot<TInput, TResult>>(() => new MutationSlot<TInput, TResult>());
        slot.Mutation = mutation;
        return (slot.Value, input => slot.Execute(input, dispatch, requestRender));
    }

    internal IDisposable PushContext<T>(Context<T> context, T value)
    {
        ArgumentNullException.ThrowIfNull(context);
        var hadPrevious = _contextValues.TryGetValue(context, out var previous);
        _contextValues[context] = value;
        return new ContextRestore(() =>
        {
            if (hadPrevious)
            {
                _contextValues[context] = previous;
            }
            else
            {
                _contextValues.Remove(context);
            }
        });
    }

    internal void SetContextValue(object context, object? value)
    {
        ArgumentNullException.ThrowIfNull(context);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _contextValues[context] = value;
    }

    internal bool RemoveContextValue(object context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _contextValues.Remove(context);
    }

    internal bool Reads(object key) => _slots.OfType<ContextSlot>().Any(slot => ReferenceEquals(slot.Key, key));

    internal void CopyContextValuesFrom(RenderContext parent)
    {
        foreach (var (context, value) in parent._contextValues)
        {
            _contextValues[context] = value;
        }
    }

    public void CommitEffects()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        foreach (var slot in _slots.OfType<EffectSlot>())
        {
            if (!slot.IsPending)
            {
                continue;
            }

            slot.Cleanup?.Invoke();
            slot.Cleanup = null;
            slot.IsPending = false;
            slot.Cleanup = slot.Effect?.Invoke();
        }

        foreach (var slot in _slots.OfType<IResourceSlot>())
        {
            slot.Commit(dispatch, requestRender);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        for (var index = _slots.Count - 1; index >= 0; index--)
        {
            if (_slots[index] is EffectSlot { Cleanup: { } cleanup } effectSlot)
            {
                effectSlot.Cleanup = null;
                cleanup();
            }

            if (_slots[index] is IResourceSlot resourceSlot)
            {
                resourceSlot.Dispose();
            }

            if (_slots[index] is IMutationSlot mutationSlot)
            {
                mutationSlot.Dispose();
            }
        }

        _contextValues.Clear();
    }

    private TSlot GetSlot<TSlot>(Func<TSlot> create)
        where TSlot : class, IHookSlot
    {
        if (!_isRendering)
        {
            throw new InvalidOperationException("Hooks must be called from Component.Render().");
        }

        var slotIndex = _nextSlot++;
        if (_expectedHookCount is int expectedHookCount && slotIndex >= expectedHookCount)
        {
            throw new InvalidOperationException(
                $"Component hook order changed: this render called more than the expected {expectedHookCount} hook(s).");
        }

        if (slotIndex == _slots.Count)
        {
            var slot = create();
            _slots.Add(slot);
            return slot;
        }

        if (_slots[slotIndex] is TSlot existing)
        {
            return existing;
        }

        throw new InvalidOperationException($"The hook type at position {slotIndex} changed between renders.");
    }

    internal static bool DepsEqual(IReadOnlyList<object?>? previous, IReadOnlyList<object?>? next)
    {
        if (previous is null || next is null)
        {
            return previous is null && next is null;
        }

        if (previous.Count != next.Count)
        {
            return false;
        }

        for (var index = 0; index < next.Count; index++)
        {
            if (!Equals(previous[index], next[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool DependenciesEqual(IReadOnlyList<object?>? previous, IReadOnlyList<object?> next) =>
        DepsEqual(previous, next);

    private interface IHookSlot { }

    private sealed class StateSlot<T>(T value) : IHookSlot
    {
        public T Value { get; set; } = value;
    }

    private sealed class RefSlot<T>(Ref<T> value) : IHookSlot
    {
        public Ref<T> Value { get; } = value;
    }

    private sealed class MemoSlot : IHookSlot
    {
        public object? Value { get; set; }
        public Type? ValueType { get; set; }
        public object?[]? Dependencies { get; set; }
        public bool IsInitialized { get; set; }
    }

    private sealed class EffectSlot : IHookSlot
    {
        public object?[]? Dependencies { get; set; }
        public Func<Action?>? Effect { get; set; }
        public Action? Cleanup { get; set; }
        public bool IsInitialized { get; set; }
        public bool IsPending { get; set; }
    }

    private sealed class ContextSlot : IHookSlot { public object? Key { get; set; } }

    private interface IResourceSlot
    {
        void Commit(Action<Action> dispatch, Action requestRender);
        void Dispose();
    }

    private sealed class ResourceSlot<T> : IHookSlot, IResourceSlot
    {
        private readonly string _hookId = Guid.NewGuid().ToString("N");
        private readonly Action<string> _onCacheEntryChanged;
        private QueryCache? _cache;
        private Hooks.PendingScope? _pendingScope;
        private IHookDispatcher? _dispatcher;
        private Action? _requestRender;
        private CancellationTokenSource? _cancellation;
        private Timer? _retryTimer;
        private Func<CancellationToken, Task<T>>? _fetcher;
        private ResourceOptions _options = ResourceOptions.Default;
        private object?[]? _dependencies;
        private string _cacheKey = string.Empty;
        private bool _checkDependencies = true;
        private bool _isInitialized;
        private bool _isDisposed;
        private bool _isSubscribed;
        private bool _requestPending;
        private bool _inFlight;
        private long _generation;
        private AsyncValue<T> _value = AsyncValue<T>.Loading.Instance;

        public ResourceSlot() => _onCacheEntryChanged = OnCacheEntryChanged;

        public AsyncValue<T> Value => _value;

        public void Configure(
            Func<CancellationToken, Task<T>> fetcher,
            object?[] dependencies,
            ResourceOptions options,
            QueryCache cache,
            Hooks.PendingScope? pendingScope,
            Action requestRender)
        {
            _fetcher = fetcher;
            _options = options;
            _requestRender = requestRender;
            _dispatcher ??= TryCaptureCurrentDispatcher();

            bool cacheChanged = !ReferenceEquals(_cache, cache);
            if (cacheChanged)
            {
                UnsubscribeCurrent();
                if (_cache is not null) _cache.EntryChanged -= _onCacheEntryChanged;
                _cache = cache;
                _cache.EntryChanged += _onCacheEntryChanged;
            }

            SetPendingScope(pendingScope);

            bool checkDependencies = options.CacheKey is null;
            var nextDependencies = dependencies.ToArray();
            var nextKey = options.CacheKey ?? $"{_hookId}/{DependenciesHash(nextDependencies)}";
            bool dependenciesChanged = _isInitialized &&
                (_checkDependencies != checkDependencies ||
                 !StringComparer.Ordinal.Equals(_cacheKey, nextKey) ||
                 (checkDependencies && !RenderContext.DepsEqual(_dependencies, nextDependencies)));

            if (!_isInitialized || cacheChanged || dependenciesChanged)
            {
                TransitionToKey(nextKey, nextDependencies, checkDependencies);
                EnterKey();
                return;
            }

            ReconcileWithCache();
        }

        public void Commit(Action<Action> dispatch, Action requestRender)
        {
            if (_isDisposed || !_requestPending || _inFlight || _fetcher is null || _cache is null)
            {
                return;
            }

            _requestPending = false;
            _inFlight = true;
            _cancellation = new CancellationTokenSource();
            StartAttempt(0, inlineSyncResult: true, _generation, _cancellation, dispatch, requestRender);
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _generation++;
            CancelCurrent();
            UnsubscribeCurrent();
            if (_cache is not null) _cache.EntryChanged -= _onCacheEntryChanged;
            _pendingScope?.Unregister(this);
            _pendingScope = null;
        }

        private void TransitionToKey(string key, object?[] dependencies, bool checkDependencies)
        {
            CancelCurrent();
            if (_cache is null)
            {
                throw new InvalidOperationException("UseResource requires an ambient QueryCache.");
            }

            if (_isSubscribed && !StringComparer.Ordinal.Equals(_cacheKey, key))
            {
                UnsubscribeCurrent();
            }

            _cacheKey = key;
            _dependencies = dependencies;
            _checkDependencies = checkDependencies;
            _isInitialized = true;
            if (!_isSubscribed)
            {
                _cache.Subscribe(key);
                _isSubscribed = true;
            }

            SetValue(AsyncValue<T>.Loading.Instance);
        }

        private void EnterKey()
        {
            if (_cache is null) return;
            if (_cache.TryGetResource<T>(_cacheKey, CacheDependencies, out var entry))
            {
                if (_cache.UtcNow() - entry.FetchedAt <= _options.EffectiveStaleTime)
                {
                    _requestPending = false;
                    SetValue(new AsyncValue<T>.Data(entry.Value));
                    return;
                }

                _requestPending = true;
                SetValue(new AsyncValue<T>.Reloading(entry.Value));
                return;
            }

            _requestPending = _options.RefetchOnMount;
            SetValue(AsyncValue<T>.Loading.Instance);
        }

        private void ReconcileWithCache()
        {
            if (_cache is null) return;
            if (_value is AsyncValue<T>.Data &&
                !_cache.TryGetResource<T>(_cacheKey, CacheDependencies, out _))
            {
                // Keep the current value visible while an invalidated entry is fetched again.
                _requestPending = true;
            }
            else if (_value is AsyncValue<T>.Loading && !_inFlight && !_requestPending && _options.RefetchOnMount)
            {
                _requestPending = true;
                NotifyPending();
            }
        }

        private void SetPendingScope(Hooks.PendingScope? pendingScope)
        {
            if (ReferenceEquals(_pendingScope, pendingScope)) return;
            _pendingScope?.Unregister(this);
            _pendingScope = pendingScope;
            _pendingScope?.Register(this, IsBlockingLoad);
        }

        private bool IsBlockingLoad => _value is AsyncValue<T>.Loading && (_requestPending || _inFlight);

        private void SetValue(AsyncValue<T> value)
        {
            _value = value;
            NotifyPending();
        }

        private void NotifyPending() => _pendingScope?.SetLoading(this, IsBlockingLoad);

        private void OnCacheEntryChanged(string key)
        {
            if (_isDisposed || !StringComparer.Ordinal.Equals(key, _cacheKey) ||
                _value is not AsyncValue<T>.Data || _cache is null ||
                _cache.TryGetResource<T>(key, CacheDependencies, out _))
            {
                return;
            }

            _requestRender?.Invoke();
        }

        private object?[]? CacheDependencies => _checkDependencies ? _dependencies : null;

        private void StartAttempt(
            int attempt,
            bool inlineSyncResult,
            long generation,
            CancellationTokenSource cancellation,
            Action<Action> dispatch,
            Action requestRender)
        {
            if (!IsCurrent(generation, cancellation) || _fetcher is null) return;

            Task<T> task;
            try
            {
                task = _fetcher(cancellation.Token) ??
                    throw new InvalidOperationException("A resource fetcher returned a null task.");
            }
            catch (Exception exception)
            {
                HandleFailure(attempt, exception, generation, cancellation, dispatch, requestRender);
                return;
            }

            if (inlineSyncResult && task.IsCompletedSuccessfully)
            {
                CompleteSuccess(task.Result, generation, cancellation, dispatch, requestRender);
                return;
            }

            if (task.IsCanceled)
            {
                if (!cancellation.IsCancellationRequested)
                    HandleFailure(attempt, new OperationCanceledException("The resource fetch was canceled."),
                        generation, cancellation, dispatch, requestRender);
                return;
            }

            if (task.IsFaulted)
            {
                HandleFailure(attempt, task.Exception!.GetBaseException(), generation, cancellation, dispatch, requestRender);
                return;
            }

            _ = CompleteAsync(task, attempt, generation, cancellation, dispatch, requestRender);
        }

        private async Task CompleteAsync(
            Task<T> task,
            int attempt,
            long generation,
            CancellationTokenSource cancellation,
            Action<Action> dispatch,
            Action requestRender)
        {
            T value;
            try
            {
                value = await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                HandleFailure(attempt, NormalizeException(exception), generation, cancellation, dispatch, requestRender);
                return;
            }

            CompleteSuccess(value, generation, cancellation, dispatch, requestRender);
        }

        private void CompleteSuccess(
            T value,
            long generation,
            CancellationTokenSource cancellation,
            Action<Action> dispatch,
            Action requestRender)
        {
            Post(() =>
            {
                if (!IsCurrent(generation, cancellation)) return;
                _cache!.SetResource(_cacheKey, value, _options.EffectiveStaleTime,
                    _options.EffectiveCacheTime, CacheDependencies);
                FinishRequest(cancellation);
                SetValue(new AsyncValue<T>.Data(value));
                requestRender();
            }, dispatch);
        }

        private void HandleFailure(
            int attempt,
            Exception exception,
            long generation,
            CancellationTokenSource cancellation,
            Action<Action> dispatch,
            Action requestRender)
        {
            if (!IsCurrent(generation, cancellation)) return;
            if (attempt < _options.RetryCount)
            {
                var delayMs = Math.Min(30_000, 100 * Math.Pow(2, Math.Min(attempt, 16)));
                _retryTimer?.Dispose();
                _retryTimer = new Timer(_ =>
                {
                    _retryTimer?.Dispose();
                    _retryTimer = null;
                    Post(() => StartAttempt(attempt + 1, inlineSyncResult: false,
                        generation, cancellation, dispatch, requestRender), dispatch);
                }, null, TimeSpan.FromMilliseconds(delayMs), Timeout.InfiniteTimeSpan);
                return;
            }

            var error = NormalizeException(exception);
            Post(() =>
            {
                if (!IsCurrent(generation, cancellation)) return;
                FinishRequest(cancellation);
                SetValue(new AsyncValue<T>.Error(error));
                requestRender();
            }, dispatch);
        }

        private void FinishRequest(CancellationTokenSource cancellation)
        {
            _inFlight = false;
            _requestPending = false;
            _retryTimer?.Dispose();
            _retryTimer = null;
            if (ReferenceEquals(_cancellation, cancellation)) _cancellation = null;
            cancellation.Dispose();
        }

        private bool IsCurrent(long generation, CancellationTokenSource cancellation) =>
            !_isDisposed && generation == _generation &&
            ReferenceEquals(_cancellation, cancellation) && !cancellation.IsCancellationRequested;

        private void CancelCurrent()
        {
            _generation++;
            _requestPending = false;
            _inFlight = false;
            _retryTimer?.Dispose();
            _retryTimer = null;
            var cancellation = _cancellation;
            _cancellation = null;
            if (cancellation is null) return;
            try { cancellation.Cancel(); }
            finally { cancellation.Dispose(); }
        }

        private void UnsubscribeCurrent()
        {
            if (!_isSubscribed || _cache is null) return;
            try { _cache.Unsubscribe(_cacheKey); }
            catch (InvalidOperationException) { /* defensive against an externally disposed cache */ }
            _isSubscribed = false;
        }

        private void Post(Action action, Action<Action> dispatch)
        {
            if (_dispatcher is { } dispatcher) dispatcher.Post(() => dispatch(action));
            else dispatch(action);
        }

        private static Exception NormalizeException(Exception exception) =>
            exception is AggregateException aggregate ? aggregate.GetBaseException() : exception;

        private static int DependenciesHash(IReadOnlyList<object?> dependencies)
        {
            unchecked
            {
                int hash = 17;
                foreach (var dependency in dependencies)
                    hash = hash * 31 + (dependency?.GetHashCode() ?? 0);
                return hash;
            }
        }

        private static IHookDispatcher? TryCaptureCurrentDispatcher()
        {
#if WINDOWS
            try
            {
                var dispatcher = System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread);
                return dispatcher is null ? null : new WpfDispatcherHookDispatcher(dispatcher);
            }
            catch (global::System.Runtime.InteropServices.COMException)
            {
                return null;
            }
#else
            return null;
#endif
        }
    }

    private interface IMutationSlot
    {
        void Dispose();
    }

    private sealed class MutationSlot<TInput, TResult> : IHookSlot, IMutationSlot
    {
        private CancellationTokenSource? _cancellation;
        private bool _isDisposed;
        private long _generation;

        public Func<TInput, CancellationToken, Task<TResult>>? Mutation { get; set; }
        public MutationValue<TResult> Value { get; private set; } = MutationValue<TResult>.Idle.Instance;

        public Task<TResult> Execute(TInput input, Action<Action> dispatch, Action requestRender)
        {
            if (_isDisposed)
            {
                return Task.FromException<TResult>(new ObjectDisposedException(nameof(RenderContext)));
            }

            var completion = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            dispatch(() =>
            {
                if (_isDisposed)
                {
                    completion.TrySetException(new ObjectDisposedException(nameof(RenderContext)));
                    return;
                }

                CancelCurrent();
                var cancellation = new CancellationTokenSource();
                _cancellation = cancellation;
                var generation = ++_generation;
                Value = MutationValue<TResult>.Pending.Instance;
                requestRender();
                _ = RunAsync(input, Mutation!, cancellation, generation, dispatch, requestRender, completion);
            });

            return completion.Task;
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _generation++;
            CancelCurrent();
        }

        private async Task RunAsync(
            TInput input,
            Func<TInput, CancellationToken, Task<TResult>> mutation,
            CancellationTokenSource cancellation,
            long generation,
            Action<Action> dispatch,
            Action requestRender,
            TaskCompletionSource<TResult> completion)
        {
            MutationValue<TResult> result;
            try
            {
                var task = mutation(input, cancellation.Token) ??
                    throw new InvalidOperationException("A mutation returned a null task.");
                var value = await task.ConfigureAwait(false);
                result = new MutationValue<TResult>.Success(value);
                completion.TrySetResult(value);
            }
            catch (OperationCanceledException exception)
            {
                result = new MutationValue<TResult>.Error(exception);
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                result = new MutationValue<TResult>.Error(exception is AggregateException aggregate
                    ? aggregate.GetBaseException()
                    : exception);
                completion.TrySetException(exception);
            }

            dispatch(() =>
            {
                if (_isDisposed || generation != _generation || !ReferenceEquals(_cancellation, cancellation))
                {
                    cancellation.Dispose();
                    return;
                }

                _cancellation = null;
                cancellation.Dispose();
                Value = result;
                requestRender();
            });
        }

        private void CancelCurrent()
        {
            var cancellation = _cancellation;
            _cancellation = null;
            if (cancellation is null)
            {
                return;
            }

            try
            {
                cancellation.Cancel();
            }
            finally
            {
                cancellation.Dispose();
            }
        }
    }

    private sealed class ContextRestore(Action restore) : IDisposable
    {
        private Action? _restore = restore;
        public void Dispose() => Interlocked.Exchange(ref _restore, null)?.Invoke();
    }
}
