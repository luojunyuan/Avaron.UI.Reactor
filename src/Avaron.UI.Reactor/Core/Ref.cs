namespace Avaron.UI.Reactor;

/// <summary>A stable mutable reference value that does not trigger a component render when changed.</summary>
public sealed class Ref<T>(T initial)
{
    public T Current { get; set; } = initial;
}
