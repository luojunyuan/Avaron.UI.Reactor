using Microsoft.Extensions.Logging;
using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor.Hosting;

public sealed class ReactorHostControl : ReactorHost
{
    private Type? _componentType;
    private bool _configurationMounted;

    public ReactorHostControl() : this(null) { }

    public ReactorHostControl(Component? component = null, ILogger? logger = null)
    {
        Logger = logger;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        if (component is not null) Mount(component);
    }

    internal ILogger? Logger { get; }
    public Func<Component>? ComponentFactory { get; set; }

    public Type? ComponentType
    {
        get => _componentType;
        set
        {
            if (value is not null && (!typeof(Component).IsAssignableFrom(value) || value.IsAbstract))
                throw new ArgumentException("ComponentType must be a concrete Reactor component.", nameof(value));
            _componentType = value;
        }
    }

    public object? Props { get; set; }
    public Reconciler Reconciler => NativeReconciler;
    public new RenderStats Stats => base.Stats;

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs args)
    {
        if (RootComponent is not null || _configurationMounted) return;
        var component = ComponentFactory?.Invoke() ??
            (ComponentType is { } type ? (Component?)Activator.CreateInstance(type) : null);
        if (component is null) return;
        if (component is IPropsComponent receiver && Props is not null)
            receiver.SetProps(Props, true);
        Mount(component);
        _configurationMounted = true;
    }

    private void OnUnloaded(object sender, System.Windows.RoutedEventArgs args)
    {
        if (!_configurationMounted) return;
        UnmountCurrent();
        _configurationMounted = false;
    }
}
