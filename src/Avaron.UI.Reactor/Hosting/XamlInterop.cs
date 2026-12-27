using System.Windows;
using System.Windows.Controls;

namespace Avaron.UI.Reactor.Hosting;

/// <summary>Registers WPF XAML factories on an independently configured reconciler.</summary>
public static class XamlInterop
{
    public static void Register(Reconciler reconciler)
    {
        ArgumentNullException.ThrowIfNull(reconciler);
        Register<XamlPageElement, Frame>(reconciler);
        Register<XamlHostElement, FrameworkElement>(reconciler);
    }

    private static void Register<TElement, TControl>(Reconciler reconciler)
        where TElement : WpfElement where TControl : FrameworkElement
    {
        if (reconciler.IsElementTypeRegistered(typeof(TElement))) return;
        reconciler.RegisterType<TElement, TControl>(
            static (_, element, _) =>
            {
                var control = (TControl)element.Create();
                element.Patch(control, null);
                return control;
            },
            static (_, oldElement, element, control, _) =>
            {
                element.Patch(control, oldElement);
                return null;
            });
    }
}
