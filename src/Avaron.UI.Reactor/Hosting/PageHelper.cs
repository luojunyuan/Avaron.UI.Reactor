using System.Windows.Controls;
using System.Windows.Navigation;

namespace Avaron.UI.Reactor.Hosting;

/// <summary>Mount a component on a WPF page using NavigationEventArgs.ExtraData for props.</summary>
public static class PageHelper
{
    /// <summary>
    /// Creates a ReactorHostControl, mounts the component, and sets it as the page's content.
    /// Passes navigation parameters as props if the component accepts them.
    /// </summary>
    public static ReactorHostControl Mount<TComponent>(Page page, NavigationEventArgs e)
        where TComponent : Component, new()
    {
        var host = new ReactorHostControl();
        var component = new TComponent();

        if (e.ExtraData is not null && component is IPropsComponent receiver)
            receiver.SetProps(e.ExtraData, true);

        host.Mount(component);
        page.Content = host;
        return host;
    }

    /// <summary>
    /// Creates a ReactorHostControl, mounts the component with typed props, and sets it as the page's content.
    /// </summary>
    public static ReactorHostControl Mount<TComponent, TProps>(Page page, NavigationEventArgs e)
        where TComponent : Component<TProps>, new()
    {
        var host = new ReactorHostControl();
        var component = new TComponent();

        if (e.ExtraData is TProps props)
            component.Props = props;

        host.Mount(component);
        page.Content = host;
        return host;
    }

    /// <summary>
    /// Disposes the ReactorHostControl and clears the reference.
    /// </summary>
    public static void Unmount(ref ReactorHostControl? host)
    {
        host?.Dispose();
        host = null;
    }
}
