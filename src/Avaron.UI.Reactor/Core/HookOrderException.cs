namespace Avaron.UI.Reactor.Core;

/// <summary>Raised when a component changes its hook count or the type of a hook slot.</summary>
public sealed class HookOrderException : InvalidOperationException
{
    public HookOrderException(string message) : base(message) { }
}
