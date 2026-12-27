namespace Avaron.UI.Reactor.Core;

public delegate Element? RenderErrorHandler(RenderError error);

public enum RenderErrorSource
{
    RootRender,
    ComponentRender,
    Reconcile,
    Effects,
    Cleanup
}

public sealed class RenderError
{
    internal RenderError(Exception exception, RenderErrorSource source, string? componentName, bool isHostLevel)
    {
        Exception = exception;
        Source = source;
        ComponentName = componentName;
        IsHostLevel = isHostLevel;
    }

    public Exception Exception { get; }
    public RenderErrorSource Source { get; }
    public string? ComponentName { get; }
    public bool IsHostLevel { get; }
    public bool IsPropagationRequested { get; private set; }
    public void Propagate() => IsPropagationRequested = true;
}
