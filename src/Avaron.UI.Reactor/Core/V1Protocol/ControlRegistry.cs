using System.Collections.Concurrent;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

public static class ControlRegistry
{
    private static readonly ConcurrentDictionary<Type, Func<IHandlerEntry>> Exact = new();
    private static readonly ConcurrentDictionary<Type, Func<IHandlerEntry>> Derived = new();

    public static void Register<TElement, TControl>(Func<IElementHandler<TElement, TControl>> handlerFactory)
        where TElement : Element where TControl : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(handlerFactory);
        Exact.TryAdd(typeof(TElement), () => new HandlerEntry<TElement, TControl>(handlerFactory()));
    }

    public static void RegisterForDerivedTypes<TBase, TControl>(Func<IElementHandler<TBase, TControl>> handlerFactory)
        where TBase : Element where TControl : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(handlerFactory);
        Derived.TryAdd(typeof(TBase), () => new HandlerEntry<TBase, TControl>(handlerFactory()));
    }

    public static void RegisterDecorator<TElement>(Func<IDecoratorElementHandler<TElement>> handlerFactory)
        where TElement : Element
    {
        ArgumentNullException.ThrowIfNull(handlerFactory);
        Exact.TryAdd(typeof(TElement), () => new DecoratorEntry<TElement>(handlerFactory()));
    }

    public static void RegisterDecoratorForDerivedTypes<TBase>(Func<IDecoratorElementHandler<TBase>> handlerFactory)
        where TBase : Element
    {
        ArgumentNullException.ThrowIfNull(handlerFactory);
        Derived.TryAdd(typeof(TBase), () => new DecoratorEntry<TBase>(handlerFactory()));
    }

    public static void Register<TElement, TControl>(Descriptor.ControlDescriptor<TElement, TControl> descriptor)
        where TElement : Element where TControl : FrameworkElement, new() =>
        Register<TElement, TControl>(() => new Descriptor.DescriptorHandler<TElement, TControl>(descriptor));

    public static void Register<TElement, TControl>(Func<Descriptor.ControlDescriptor<TElement, TControl>> factory)
        where TElement : Element where TControl : FrameworkElement, new() =>
        Register<TElement, TControl>(() => new Descriptor.DescriptorHandler<TElement, TControl>(factory()));

    public static bool Unregister<TElement>() where TElement : Element => Exact.TryRemove(typeof(TElement), out _);

    internal static Func<IHandlerEntry>? Resolve(Type elementType)
    {
        if (Exact.TryGetValue(elementType, out var entry))
            return entry;

        for (var type = elementType.BaseType; type is not null; type = type.BaseType)
        {
            if (Derived.TryGetValue(type, out entry))
                return entry;
        }

        return null;
    }
}

internal interface IHandlerEntry
{
    bool HandlesChildren { get; }
    FrameworkElement Mount(MountContext ctx, Element element);
    FrameworkElement Update(UpdateContext ctx, Element oldEl, Element newEl, FrameworkElement control);
    void ReconcileChildren(MountContext ctx, Element? oldEl, Element newEl, FrameworkElement control);
    void AfterChildrenMount(MountContext ctx, Element element, FrameworkElement control);
    void Unmount(UnmountContext ctx, Element element, FrameworkElement control);
}

internal sealed class HandlerEntry<TElement, TControl>(IElementHandler<TElement, TControl> handler) : IHandlerEntry
    where TElement : Element where TControl : FrameworkElement
{
    public bool HandlesChildren => handler.Children is not null || handler is not Descriptor.IDescriptorBackedHandler;

    public FrameworkElement Mount(MountContext ctx, Element element) => handler.Mount(ctx, (TElement)element);

    public FrameworkElement Update(UpdateContext ctx, Element oldEl, Element newEl, FrameworkElement control)
    {
        handler.Update(ctx, (TElement)oldEl, (TElement)newEl, (TControl)control);
        return control;
    }

    public void ReconcileChildren(MountContext ctx, Element? oldEl, Element newEl, FrameworkElement control)
    {
        if (handler.Children is { } strategy)
            strategy.Apply(ctx, (TElement?)oldEl, (TElement)newEl, (TControl)control);
        else
            handler.ReconcileChildren(ctx, (TElement?)oldEl!, (TElement)newEl, (TControl)control);
    }


    public void AfterChildrenMount(MountContext ctx, Element element, FrameworkElement control) =>
        handler.AfterChildrenMount(ctx, (TElement)element, (TControl)control);

    public void Unmount(UnmountContext ctx, Element element, FrameworkElement control)
    {
        handler.ChildrenForUnmount?.Release(ctx, (TElement)element, (TControl)control);
        handler.Unmount(ctx, (TControl)control);
    }
}

internal sealed class DecoratorEntry<TElement>(IDecoratorElementHandler<TElement> handler) : IHandlerEntry
    where TElement : Element
{
    public bool HandlesChildren => true;

    public FrameworkElement Mount(MountContext ctx, Element element) => (FrameworkElement)handler.Mount(ctx, (TElement)element);

    public FrameworkElement Update(UpdateContext ctx, Element oldEl, Element newEl, FrameworkElement control) =>
        (FrameworkElement)handler.Update(ctx, (TElement)oldEl, (TElement)newEl, control);

    public void ReconcileChildren(MountContext ctx, Element? oldEl, Element newEl, FrameworkElement control) { }


    public void AfterChildrenMount(MountContext ctx, Element element, FrameworkElement control) { }

    public void Unmount(UnmountContext ctx, Element element, FrameworkElement control) =>
        handler.Unmount(ctx, (TElement)element, control);
}
