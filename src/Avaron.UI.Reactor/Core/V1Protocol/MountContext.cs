using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

public readonly ref struct MountContext
{
    private readonly Reconciler _reconciler;
    private readonly Action _requestRerender;
    private readonly RenderContext? _renderContext;
    private readonly Reconciler.ProtocolChildScope _children;

    internal MountContext(Reconciler reconciler, Action requestRerender, RenderContext? renderContext, Reconciler.ProtocolChildScope children)
    {
        _reconciler = reconciler;
        _requestRerender = requestRerender;
        _renderContext = renderContext;
        _children = children;
    }

    public Action RequestRerender => _requestRerender;

    public Reconciler Reconciler => _reconciler;

    public UIElement? MountChild(Element child) => _children.Reconcile(_reconciler, null, child, _renderContext);

    public UIElement? ReconcileChild(Element? oldChild, Element? newChild, UIElement? existing)
        => _children.Reconcile(_reconciler, existing, newChild, _renderContext);

    internal UIElement? ReconcileChild(UIElement? existing, Element? child, Action<UIElement> replace) =>
        _children.Reconcile(_reconciler, existing, child, _renderContext, replace);

    public void ApplySetters<T>(Action<T>[] setters, T control) where T : class
        => Reconciler.ApplySetters(setters, control);

    public ReactorBinding<TElement> BindFor<TElement>(FrameworkElement control, TElement element)
        where TElement : Element
        => new ReactorBinding<TElement>(control, element);

    internal IReadOnlyList<UIElement> ReconcileChildren(object slot, IReadOnlyList<Element> elements,
        Action<IReadOnlyList<UIElement>>? present = null) =>
        _children.Reconcile(_reconciler, slot, elements, _renderContext, present);

    public T RentControl<T>(PoolPolicy<T>? policy = null, Func<T>? factory = null) where T : class, new()
        => _reconciler.RentControl(policy, factory);



    public IDisposable PushContext<T>(Context<T> context, T value) =>
        (_renderContext ?? throw new InvalidOperationException("No render context is active.")).PushContext(context, value);

    public void AddRawRoutedHandler(UIElement target, RoutedEvent re, Delegate h, bool handledEventsToo)
        => target.AddHandler(re, h, handledEventsToo);
}

public readonly ref struct UpdateContext
{
    private readonly Reconciler _reconciler;
    private readonly Action _requestRerender;
    private readonly RenderContext? _renderContext;
    private readonly Reconciler.ProtocolChildScope _children;

    internal UpdateContext(Reconciler reconciler, Action requestRerender, RenderContext? renderContext, Reconciler.ProtocolChildScope children)
    {
        _reconciler = reconciler;
        _requestRerender = requestRerender;
        _renderContext = renderContext;
        _children = children;
    }

    public Action RequestRerender => _requestRerender;
    public Reconciler Reconciler => _reconciler;

    public UIElement? MountChild(Element child) => _children.Reconcile(_reconciler, null, child, _renderContext);

    public UIElement? ReconcileChild(Element? oldChild, Element? newChild, UIElement? existing)
        => _children.Reconcile(_reconciler, existing, newChild, _renderContext);

    internal UIElement? ReconcileChild(UIElement? existing, Element? child, Action<UIElement> replace) =>
        _children.Reconcile(_reconciler, existing, child, _renderContext, replace);

    public void ApplySetters<T>(Action<T>[] setters, T control) where T : class
        => Reconciler.ApplySetters(setters, control);
    public ReactorBinding<TElement> BindFor<TElement>(FrameworkElement control, TElement element)
        where TElement : Element
        => new ReactorBinding<TElement>(control, element);
    public IDisposable PushContext<T>(Context<T> context, T value) =>
        (_renderContext ?? throw new InvalidOperationException("No render context is active.")).PushContext(context, value);

    public void AddRawRoutedHandler(UIElement target, RoutedEvent re, Delegate h, bool handledEventsToo)
        => target.AddHandler(re, h, handledEventsToo);
}

public readonly ref struct UnmountContext
{
    private readonly Reconciler _reconciler;

    internal UnmountContext(Reconciler reconciler)
    {
        _reconciler = reconciler;
    }

    public Action RequestRerender => static () => { };
    public Reconciler Reconciler => _reconciler;

    public void ReturnControl<T>(T control, PoolPolicy<T>? policy = null) where T : class
        => _reconciler.ReturnControl(control, policy);
}
