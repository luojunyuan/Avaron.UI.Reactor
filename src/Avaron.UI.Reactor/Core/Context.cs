namespace Avaron.UI.Reactor;

/// <summary>Typed context key with a default value for component hooks.</summary>
public sealed class Context<T>(T defaultValue, string? name = null)
{
    public T DefaultValue { get; } = defaultValue;
    public string Name { get; } = name ?? typeof(T).Name;

    public override string ToString() => Name;
}
