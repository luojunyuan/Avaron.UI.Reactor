namespace Avaron.UI.Reactor;

/// <summary>Marshals async resource completions onto the UI dispatcher.</summary>
public interface IHookDispatcher
{
    void Post(Action action);
}
