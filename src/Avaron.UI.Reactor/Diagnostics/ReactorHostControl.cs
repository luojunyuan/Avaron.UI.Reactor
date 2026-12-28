using Microsoft.Extensions.Logging;
using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor.Hosting;

public sealed class ReactorHostControl : ReactorHost
{
    public new Action<double, double, double>? OnRenderComplete
    {
        get => base.OnRenderComplete;
        set => base.OnRenderComplete = value;
    }
    public new RenderErrorHandler? RenderErrorHandler
    {
        get => base.RenderErrorHandler;
        set => base.RenderErrorHandler = value;
    }
    public new RenderErrorHandler? EffectiveRenderErrorHandler => base.EffectiveRenderErrorHandler;
    public new bool IsIdle => base.IsIdle;
    public new Task WaitForIdleAsync(int maxYields = 50) => base.WaitForIdleAsync(maxYields);

    private Type? _componentType;
    private bool _configurationMounted;

    public ReactorHostControl() : this(null) { }

    public ReactorHostControl(Component? component = null, ILogger? logger = null) : base(logger)
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        if (component is not null) Mount(component);
    }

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
    public new Reconciler Reconciler => base.Reconciler;
    public new RenderStats Stats => base.Stats;

    // Explicit mounts take over from a component created by Loaded. They must
    // remain mounted when a WPF template moves the host between visual parents.
    public override void Mount(Component component)
    {
        base.Mount(component);
        _configurationMounted = false;
    }

    public override void Mount(Func<RenderContext, Element> renderFunc)
    {
        base.Mount(renderFunc);
        _configurationMounted = false;
    }

    public override void Dispose()
    {
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        _configurationMounted = false;
        base.Dispose();
    }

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
