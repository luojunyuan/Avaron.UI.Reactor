namespace Avaron.UI.Reactor;

public abstract class ContextBase
{
    internal abstract object? DefaultValueBoxed { get; }
    internal abstract Type ValueType { get; }
    internal virtual string? DiagnosticName => null;
}

/// <summary>Typed context key with a default value for component hooks.</summary>
public sealed class Context<T>(T defaultValue, [System.Runtime.CompilerServices.CallerMemberName] string? name = null) : ContextBase
{
    internal override object? DefaultValueBoxed => DefaultValue;
    internal override Type ValueType => typeof(T);
    internal override string? DiagnosticName => Name;
    public T DefaultValue { get; } = defaultValue;
    public string Name { get; } = name ?? typeof(T).Name;

    public override string ToString() => Name;
}
