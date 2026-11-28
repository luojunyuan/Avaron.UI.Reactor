namespace Avaron.UI.Reactor;

/// <summary>Current result of a component's asynchronous resource request.</summary>
public abstract record AsyncValue<T>
{
    /// <summary>No value is available while the first request is running.</summary>
    public sealed record Loading : AsyncValue<T>
    {
        public static Loading Instance { get; } = new();
    }

    /// <summary>The request completed successfully.</summary>
    public sealed record Data(T Value) : AsyncValue<T>;

    /// <summary>The request failed.</summary>
    public sealed record Error(Exception Exception) : AsyncValue<T>;

    /// <summary>Matches the resource state. Reloading uses the loading arm unless supplied.</summary>
    public TResult Match<TResult>(
        Func<TResult> loading,
        Func<T, TResult> loaded,
        Func<Exception, TResult> error,
        Func<T, TResult>? reloading = null) => this switch
    {
        Loading => loading(),
        Data data => loaded(data.Value),
        Error failure => error(failure.Exception),
        Reloading refresh => reloading is null ? loading() : reloading(refresh.Previous),
        _ => throw new InvalidOperationException($"Unknown {nameof(AsyncValue<T>)} state '{GetType().FullName}'.")
    };

    /// <summary>A request is running while its previous result remains available.</summary>
    public sealed record Reloading(T Previous) : AsyncValue<T>;
}
