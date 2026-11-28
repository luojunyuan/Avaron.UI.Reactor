using System.Windows.Threading;

namespace Avaron.UI.Reactor;

internal sealed class WpfDispatcherHookDispatcher(Dispatcher dispatcher) : IHookDispatcher
{
    private readonly Dispatcher _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (_dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished || _dispatcher.CheckAccess())
        {
            action();
            return;
        }

        _dispatcher.BeginInvoke(DispatcherPriority.DataBind, action);
    }
}
