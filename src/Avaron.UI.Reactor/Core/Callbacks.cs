namespace Avaron.UI.Reactor.Core;

/// <summary>
/// Excludes callback identity from props equality. Read Value from the current props
/// when dispatching an event so a memoized component uses the latest callback.
/// </summary>
public sealed record Callbacks<T>(T Value)
{
    public bool Equals(Callbacks<T>? other) => other is not null;
    public override int GetHashCode() => 0;
    public static implicit operator Callbacks<T>(T value) => new(value);
}
