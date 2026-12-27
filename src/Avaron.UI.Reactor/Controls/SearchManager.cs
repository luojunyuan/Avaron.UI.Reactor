using System.Windows;
using System.Windows.Threading;

namespace Avaron.UI.Reactor;

/// <summary>
/// Runs a debounced asynchronous search and discards work belonging to an old
/// query. All state transitions are serialized so a timer callback and a UI
/// thread search cannot publish conflicting results.
/// </summary>
public sealed class SearchManager<T> : IDisposable
{
    private readonly Lock _lock = new();
    private readonly int _debounceMs;
    private readonly Func<string, CancellationToken, Task<IReadOnlyList<T>>> _search;
    private CancellationTokenSource? _cts;
    private Timer? _debounceTimer;
    private long _generation;
    private bool _disposed;

    public SearchState State { get; private set; } = SearchState.Idle;
    public IReadOnlyList<T> Results { get; private set; } = Array.Empty<T>();
    public string? ErrorText { get; private set; }

    /// <summary>Raised after a state or result change.</summary>
    public event Action? StateChanged;

    public SearchManager(
        Func<string, CancellationToken, Task<IReadOnlyList<T>>> search,
        int debounceMs = 300)
    {
        _search = search ?? throw new ArgumentNullException(nameof(search));
        _debounceMs = Math.Max(0, debounceMs);
    }

    /// <summary>Triggers a debounced search and cancels any previous query.</summary>
    public void Search(string query)
    {
        // Keep the preview.19 behavior for callers that pass a null string at
        // runtime even though the nullable signature is non-nullable.
        query ??= string.Empty;

        CancellationToken token = default;
        long generation;
        bool reset;

        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            CancelCurrent_NoLock();
            generation = ++_generation;
            reset = query.Length == 0;
            if (!reset)
            {
                ErrorText = null;
                _cts = new CancellationTokenSource();
                token = _cts.Token;
                _debounceTimer = new Timer(
                    static state =>
                    {
                        var request = (SearchRequest)state!;
                        _ = request.Owner.RunSearchAsync(request.Query, request.Token, request.Generation);
                    },
                    new SearchRequest(this, query, token, generation),
                    _debounceMs,
                    Timeout.Infinite);
            }
            else
            {
                State = SearchState.Idle;
                Results = Array.Empty<T>();
                ErrorText = null;
            }
        }

        if (reset)
        {
            RaiseStateChanged();
        }
    }

    /// <summary>Cancels current work and returns to the idle state.</summary>
    public void Cancel()
    {
        bool changed;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            CancelCurrent_NoLock();
            ++_generation;
            changed = State != SearchState.Idle || Results.Count != 0 || ErrorText is not null;
            State = SearchState.Idle;
            Results = Array.Empty<T>();
            ErrorText = null;
        }

        if (changed)
        {
            RaiseStateChanged();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ++_generation;
            CancelCurrent_NoLock();
            _cts = null;
            _debounceTimer = null;
        }
    }

    private void CancelCurrent_NoLock()
    {
        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // A completed query may have disposed its source while a new
            // query is being started. Cancellation is already satisfied.
        }

        _cts?.Dispose();
        _cts = null;
        _debounceTimer?.Dispose();
        _debounceTimer = null;
    }

    private async Task RunSearchAsync(string query, CancellationToken token, long generation)
    {
        lock (_lock)
        {
            if (_disposed || generation != _generation || token.IsCancellationRequested)
            {
                return;
            }

            State = SearchState.Loading;
            ErrorText = null;
        }
        RaiseStateChanged();

        IReadOnlyList<T>? results = null;
        Exception? failure = null;
        try
        {
            results = await _search(query, token).ConfigureAwait(false) ?? Array.Empty<T>();
            token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        lock (_lock)
        {
            if (_disposed || generation != _generation || token.IsCancellationRequested)
            {
                return;
            }

            if (failure is not null)
            {
                State = SearchState.Error;
                Results = Array.Empty<T>();
                ErrorText = failure.Message;
            }
            else
            {
                Results = results ?? Array.Empty<T>();
                ErrorText = null;
                State = Results.Count == 0 ? SearchState.Empty : SearchState.Results;
            }
        }

        RaiseStateChanged();
    }

    private void RaiseStateChanged()
    {
        var handler = StateChanged;
        if (handler is null)
        {
            return;
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished ||
            dispatcher.CheckAccess())
        {
            if (!IsDisposed())
            {
                handler.Invoke();
            }

            return;
        }

        _ = dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
        {
            if (!IsDisposed())
            {
                handler.Invoke();
            }
        }));
    }

    private bool IsDisposed()
    {
        lock (_lock)
        {
            return _disposed;
        }
    }

    private sealed record SearchRequest(
        SearchManager<T> Owner,
        string Query,
        CancellationToken Token,
        long Generation);
}
