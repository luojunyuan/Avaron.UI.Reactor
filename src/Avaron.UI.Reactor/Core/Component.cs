namespace Avaron.UI.Reactor;

/// <summary>Base type for a stateful component that returns an immutable element tree.</summary>
public abstract partial class Component
{
    private RenderContext? _context;

    /// <summary>Describes this component's UI. Hooks must be called in the same order on every render.</summary>
    public abstract Element Render();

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
        params object?[] dependencies) => Hooks.UseResource(fetcher, dependencies);

    /// <summary>Convenience overload for requests that do not need cancellation.</summary>
    protected AsyncValue<T> UseResource<T>(Func<Task<T>> fetcher, params object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(fetcher);
        return Hooks.UseResource(_ => fetcher(), dependencies);
    }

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
        _ = GetSlot<ContextSlot>(() => new ContextSlot());
        return _contextValues.TryGetValue(context, out var value) ? (T)value! : context.DefaultValue;
    }

    public AsyncValue<T> UseResource<T>(Func<CancellationToken, Task<T>> fetcher, object?[] dependencies)
    {
        ArgumentNullException.ThrowIfNull(fetcher);
        ArgumentNullException.ThrowIfNull(dependencies);

        var slot = GetSlot<ResourceSlot<T>>(() => new ResourceSlot<T>());
        slot.Fetcher = fetcher;
        if (!slot.IsInitialized || !DependenciesEqual(slot.Dependencies, dependencies))
        {
            slot.Dependencies = dependencies.ToArray();
            slot.Generation++;
            slot.IsInitialized = true;
            slot.IsPending = true;
            slot.Value = AsyncValue<T>.Loading.Instance;
        }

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

    private static bool DependenciesEqual(IReadOnlyList<object?>? previous, IReadOnlyList<object?> next)
    {
        if (previous is null || previous.Count != next.Count)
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

    private sealed class ContextSlot : IHookSlot { }

    private interface IResourceSlot
    {
        void Commit(Action<Action> dispatch, Action requestRender);
        void Dispose();
    }

    private sealed class ResourceSlot<T> : IHookSlot, IResourceSlot
    {
        private CancellationTokenSource? _cancellation;
        private bool _isDisposed;

        public Func<CancellationToken, Task<T>>? Fetcher { get; set; }
        public object?[]? Dependencies { get; set; }
        public AsyncValue<T> Value { get; set; } = AsyncValue<T>.Loading.Instance;
        public long Generation { get; set; }
        public bool IsInitialized { get; set; }
        public bool IsPending { get; set; }

        public void Commit(Action<Action> dispatch, Action requestRender)
        {
            if (!IsPending || _isDisposed)
            {
                return;
            }

            IsPending = false;
            CancelCurrent();
            var cancellation = new CancellationTokenSource();
            _cancellation = cancellation;
            var generation = Generation;

            Task<T> task;
            try
            {
                task = Fetcher!(cancellation.Token) ??
                    throw new InvalidOperationException("A resource fetcher returned a null task.");
            }
            catch (Exception exception)
            {
                Complete(dispatch, requestRender, generation, cancellation, new AsyncValue<T>.Error(exception));
                return;
            }

            if (task.IsCompletedSuccessfully)
            {
                Complete(dispatch, requestRender, generation, cancellation, new AsyncValue<T>.Data(task.Result));
                return;
            }

            _ = CompleteAsync(task, dispatch, requestRender, generation, cancellation);
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            Generation++;
            CancelCurrent();
        }

        private async Task CompleteAsync(
            Task<T> task,
            Action<Action> dispatch,
            Action requestRender,
            long generation,
            CancellationTokenSource cancellation)
        {
            AsyncValue<T> result;
            try
            {
                result = new AsyncValue<T>.Data(await task.ConfigureAwait(false));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                result = new AsyncValue<T>.Error(exception is AggregateException aggregate
                    ? aggregate.GetBaseException()
                    : exception);
            }

            Complete(dispatch, requestRender, generation, cancellation, result);
        }

        private void Complete(
            Action<Action> dispatch,
            Action requestRender,
            long generation,
            CancellationTokenSource cancellation,
            AsyncValue<T> result)
        {
            dispatch(() =>
            {
                if (_isDisposed || generation != Generation || !ReferenceEquals(_cancellation, cancellation))
                {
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
