using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

public interface IElementHandler<TElement, TControl>
    where TElement : Element
    where TControl : FrameworkElement
{
    TControl Mount(MountContext ctx, TElement element);

    void Update(UpdateContext ctx, TElement oldEl, TElement newEl, TControl control);

    void Unmount(UnmountContext ctx, TControl control) { }

    void ReconcileChildren(MountContext ctx, TElement oldEl, TElement newEl, TControl control) { }

    ChildrenStrategy<TElement, TControl>? Children => null;

    ChildrenStrategy<TElement, TControl>? ChildrenForUnmount => Children;

    void AfterChildrenMount(MountContext ctx, TElement element, TControl control) { }
}
