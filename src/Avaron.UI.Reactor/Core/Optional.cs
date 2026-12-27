namespace Avaron.UI.Reactor;

/// <summary>Represents either an explicit value or an unset state.</summary>
/// <typeparam name="T">The value type stored when the optional is set.</typeparam>
public readonly struct Optional<T> : IEquatable<Optional<T>>
{
    private readonly bool _hasValue;
    private readonly T _value;

    /// <summary>Gets whether this optional contains an explicit value.</summary>
    public bool HasValue => _hasValue;

    /// <summary>Gets the stored value, or throws when the optional is unset.</summary>
    public T Value => _hasValue
        ? _value
        : throw new InvalidOperationException("Optional<T> is Unset");

    /// <summary>Gets the stored value, or <c>default</c> when unset.</summary>
    public T GetValueOrDefault() => _value;

    /// <summary>Gets the stored value, or <paramref name="fallback"/> when unset.</summary>
    public T GetValueOrDefault(T fallback) => _hasValue ? _value : fallback;

    /// <summary>Gets an unset optional.</summary>
    public static Optional<T> Unset => default;

    /// <summary>Creates an optional containing <paramref name="value"/>.</summary>
    public static Optional<T> Of(T value) => new(value);

    private Optional(T value)
    {
        _hasValue = true;
        _value = value;
    }

    /// <summary>Converts a value to an optional containing that value.</summary>
    public static implicit operator Optional<T>(T value) => new(value);

    public bool Equals(Optional<T> other) =>
        _hasValue == other._hasValue &&
        (!_hasValue || EqualityComparer<T>.Default.Equals(_value, other._value));

    public override bool Equals(object? obj) => obj is Optional<T> other && Equals(other);

    public override int GetHashCode()
    {
        if (!_hasValue)
        {
            return 0;
        }

        var valueHash = _value is null ? 0 : EqualityComparer<T>.Default.GetHashCode(_value);
        return unchecked((valueHash * 397) ^ 1);
    }

    public override string ToString() => _hasValue ? _value?.ToString() ?? "null" : "Unset";

    public static bool operator ==(Optional<T> left, Optional<T> right) => left.Equals(right);

    public static bool operator !=(Optional<T> left, Optional<T> right) => !left.Equals(right);
}
