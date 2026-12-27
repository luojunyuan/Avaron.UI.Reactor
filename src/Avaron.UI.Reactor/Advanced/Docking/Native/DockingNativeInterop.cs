using System.Windows;
using Avaron.UI.Reactor.Docking;

namespace Avaron.UI.Reactor.Docking.Native;

/// <summary>
/// Registers the WPF native docking renderer with a Reactor reconciler.
/// </summary>
/// <remarks>
/// Registration is opt in so an application can keep a reconciler isolated
/// from the docking renderer. The WPF renderer owns the visual subtree and
/// releases its child reconciler state when the host is unmounted.
/// </remarks>
public static class DockingNativeInterop
{
    /// <summary>Registers the native <see cref="DockManager"/> renderer.</summary>
    public static void Register(Reconciler reconciler)
    {
        ArgumentNullException.ThrowIfNull(reconciler);
        if (reconciler.IsElementTypeRegistered(typeof(DockManager)))
            return;

        reconciler.RegisterType<DockManager, FrameworkElement>(
            static (_, manager, _) => DockManagerWpf.Create(manager),
            static (_, oldManager, manager, control, _) =>
            {
                DockManagerWpf.Patch(control, manager, oldManager);
                return null;
            },
            static (_, control) => DockManagerWpf.Release(control));
    }
}
